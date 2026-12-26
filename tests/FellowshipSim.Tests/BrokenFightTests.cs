using FellowshipSim.Cli;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public sealed class BrokenFightTests : IDisposable
{
    private const string NoEnd = "The fight has no end", Error = "The fight stops on an error", NoDps = "The fight has no finite DPS";

    private const string Swallows = "talents=avalanche/coalescing_frost/cascading_blitz/bursting_swallows/soulfrost_torrent\n",
        Harrowing = "talents=avalanche/harrowing_ice/icy_flow/bursting_swallows/frostweavers_wrath\n";

    private const string Actions = "actions=/wrath_of_winter\nactions+=/flight_of_the_navir\nactions+=/ice_blitz\nactions+=/bursting_ice\n"
        + "actions+=/ice_comet\nactions+=/freezing_torrent\nactions+=/cold_snap\nactions+=/frost_bolt\n";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"simfell-{Guid.NewGuid():N}");

    public BrokenFightTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    public static TheoryData<string, string, string> Numbers => new()
    {
        { Swallows, "talent.bursting_swallows.proc_chance=1", NoEnd },
        { Swallows, "hero.rime.swallows_per_winter_orb=100", NoEnd },
        { Swallows, "hero.rime.anima_per_winter_orb=0", NoEnd },
        { Swallows, "hero.rime.anima_per_winter_orb=0.3", NoEnd },
        { "", "hero.rime.anima_per_winter_orb=0", NoEnd },
        { "", "ability.ice_blitz.cooldown=0", NoEnd },
        { Swallows, "hero.rime.swallows_per_winter_orb=10000", NoEnd },
        { "", "ability.bursting_ice.aoe_pulse_period=0.0001", NoEnd },
        { "", "ability.freezing_torrent.channel_tick=0.0000001", NoEnd },
        { "", "ability.bursting_ice.aoe_pulse_period=0", Error },
        { "", "ability.freezing_torrent.channel_tick=0", Error },
        { Harrowing, "talent.harrowing_ice.casted_debuff_aoe_damage_talent_stacking_damage_bonus_max_stacks=0", Error },
        { Harrowing, "talent.frostweavers_wrath.max_stacks=0", Error },
        { "", "ability.bursting_ice.buff_while_active_damage_scale_other_abilities=0", NoDps },
        { "", "ability.frost_bolt.coefficient=1E+308", NoDps },
        { "", "ability.frost_bolt.damage_multiplier=1E+306", NoDps },
    };

    private static string Profile(string talents) =>
        $"rime=\"x\"\nprimary_stat=1000\nstamina=500\ncrit_rating=200\nhaste_rating=200\nduration=240\n{talents}{Actions}";

    private static SimProfile Read(string talents, string line) => SimProfile.Parse($"{Profile(talents)}override.{line}\n");

    [Theory]
    [MemberData(nameof(Numbers))]
    public async Task A_Number_That_Breaks_A_Fight_Ends_The_Sim_With_Its_Overrides_And_The_Next_Sim_Runs(string talents, string line, string problem)
    {
        var engine = new LocalSimEngine();
        var broken = Read(talents, line);
        var plain = broken.Settings with { Overrides = null, Iterations = 8, DegreeOfParallelism = 4 };
        var before = await engine.SimulateAsync(broken.Profile, plain);
        var expected = $"{problem} with these overrides: {(line.EndsWith("0.0000001") ? line.Replace("0.0000001", "1E-07") : line)}";

        var sim = await Assert.ThrowsAsync<SimEngineException>(() => engine.SimulateAsync(broken.Profile, broken.Settings with { Iterations = 200, DegreeOfParallelism = 4 }));
        Assert.Equal(expected, sim.Message);
        var chunks = new SimChunks(broken.Profile, broken.Settings);
        Assert.Equal(expected, Assert.Throws<SimEngineException>(() => chunks.Run(0)).Message);
        Assert.Equal(expected, (await Assert.ThrowsAsync<SimEngineException>(() => engine.TraceFightAsync(broken.Profile, broken.Settings))).Message);

        Assert.Equal(before.MeanDps, (await engine.SimulateAsync(broken.Profile, plain)).MeanDps);
    }

    [Theory]
    [MemberData(nameof(Numbers))]
    public void A_Number_That_Breaks_A_Fight_Ends_The_Command_Line_With_Exit_Code_1(string talents, string line, string problem)
    {
        var path = Path.Combine(_folder, "rime.simc");
        File.WriteAllText(path, Profile(talents));
        var output = Path.Combine(_folder, "out.json");
        string[] args = ["--profile", path, "--iterations", "50", "--threads", "2", "--format", "json", "--output", output];

        Assert.NotEmpty(problem);
        Assert.Equal(1, Run([.. args, "--override", line]));
        Assert.False(File.Exists(output));
        Assert.Equal(0, Run(args));
        Assert.True(File.Exists(output));
    }

    [Fact]
    public async Task Several_Overrides_Are_All_In_The_Problem()
    {
        var broken = Read(Swallows, "talent.bursting_swallows.proc_chance=1\noverride.ability.frost_bolt.cast_time=1");

        var sim = await Assert.ThrowsAsync<SimEngineException>(() => new LocalSimEngine().SimulateAsync(broken.Profile, broken.Settings));

        Assert.Equal($"{NoEnd} with these overrides: talent.bursting_swallows.proc_chance=1, ability.frost_bolt.cast_time=1", sim.Message);
    }

    [Fact]
    public async Task A_Hundred_Swallows_Of_Flight_Of_The_Navir_Have_A_Result()
    {
        var many = Read(Swallows, "ability.flight_of_the_navir.swallow_count=100");

        var result = await new LocalSimEngine().SimulateAsync(many.Profile, many.Settings with { Iterations = 5 });

        Assert.True(result.MeanDps > 0);
        Assert.Equal(new AppliedOverride("override.ability.flight_of_the_navir.swallow_count", "Flight of the Navir", "swallow_count", 5, 100), Assert.Single(result.Overrides!));
    }

    [Fact]
    public async Task A_Loop_Inside_One_Event_That_Rolls_And_Schedules_Nothing_Ends_The_Sim()
    {
        var broken = Read("", "hero.rime.anima_per_winter_orb=0\noverride.hero.rime.swallows_per_winter_orb=0");

        var sim = await Assert.ThrowsAsync<SimEngineException>(() => new LocalSimEngine().SimulateAsync(broken.Profile, broken.Settings));

        Assert.Equal($"{NoEnd} with these overrides: hero.rime.anima_per_winter_orb=0, hero.rime.swallows_per_winter_orb=0", sim.Message);
    }

    [Fact]
    public async Task A_Damage_Taken_Or_Healing_That_Is_Not_Finite_Is_A_Problem_With_A_Finite_DPS()
    {
        var sim = Read("", "ability.frost_bolt.cast_time=1");
        var result = await new LocalSimEngine().SimulateAsync(sim.Profile, sim.Settings with { Iterations = 1 });

        Assert.Same(result, OverriddenSim.Checked(result, sim.Settings.Overrides));
        SimResult[] broken =
        [
            result with { MeanDtps = double.NaN }, result with { MeanHps = double.PositiveInfinity },
            result with { ExternalHealingTimeline = [1, double.NaN] },
        ];
        Assert.All(broken, found => Assert.Equal("The fight has no finite result with these overrides: ability.frost_bolt.cast_time=1",
            Assert.Throws<SimEngineException>(() => OverriddenSim.Checked(found, sim.Settings.Overrides)).Message));
        Assert.Same(broken[0], OverriddenSim.Checked(broken[0], null));
    }

    [Fact]
    public async Task A_Fight_Longer_Than_Its_Limit_Of_10_Seconds_Of_Real_Time_Ends_The_Sim()
    {
        EngineOverride[] overrides = [new(OverrideKind.Ability, "frost_bolt", "cast_time", 1)];
        var build = Read("", "ability.frost_bolt.cast_time=1").Profile.Build;
        var hero = HeroImporter.Import(build, EngineOverrides.Of(overrides));
        Assert.Equal(TimeSpan.FromSeconds(10), hero.FightGuard!.LongestFight);
        hero.FightGuard.LongestFight = TimeSpan.Zero;
        var simulator = new MonteCarloSimulator(() => hero, AplParser.ParseScript(Actions));

        var sim = await Assert.ThrowsAsync<SimEngineException>(() => Task.Run(() =>
            OverriddenSim.Run(overrides, () => simulator.Run(SimTime.FromSeconds(600), 1, degreeOfParallelism: 1))));

        Assert.Equal("The fight takes too long with these overrides: ability.frost_bolt.cast_time=1", sim.Message);
    }

    [Fact]
    public void One_Instant_Has_At_Most_100000_Events()
    {
        var guard = HeroImporter.Import(new CharacterBuild { Hero = "Rime" }, EngineOverrides.Of([new(OverrideKind.Ability, "frost_bolt", "cast_time", 1)])).FightGuard!;
        guard.BeginFight();
        for (var at = 0; at < 3; at++)
        {
            for (var events = 0; events < 100_000; events++) guard.Count(SimTime.FromSeconds(at));
        }
        Assert.Equal(NoEnd, Assert.Throws<BrokenFightException>(() => guard.Count(SimTime.FromSeconds(2))).Message);
    }

    [Fact]
    public void A_Hero_With_No_Override_Has_No_Guard()
    {
        var build = new CharacterBuild { Hero = "Rime", PrimaryStat = 1000, Stamina = 500 };
        Assert.Null(HeroImporter.Import(build).FightGuard);
        Assert.NotNull(HeroImporter.Import(build, EngineOverrides.Of([new(OverrideKind.Ability, "frost_bolt", "cast_time", 1)])).FightGuard);
    }

    private static int Run(params string[] args) => (int)typeof(CliOptions).Assembly.EntryPoint!.Invoke(null, [args])!;
}
