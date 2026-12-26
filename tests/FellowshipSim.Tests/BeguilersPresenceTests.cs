using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class BeguilersPresenceTests
{
    private static CharacterBuild Build(string hero) => JsonSerializer.Deserialize<CharacterBuild>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{hero.ToLowerInvariant()}_character.json")))!;

    private const string Trash = "Trash Mob";

    private static DungeonProfile Dungeon(string affixes = "beguilers_presence") => DungeonProfile.Parse(
        $"dungeon=Test\ndifficulty=1\ntime_limit=600\naffixes={affixes}\n"
        + $"pull.1=/duration=60\npull.1+=/count=3,name={Trash},hit_points=100000\n"
        + "pull.2=/duration=30,downtime=10\npull.2+=/boss.1,name=Big Imp,hit_points=1000000\n");

    private sealed class Rolls(IOutcomeSource inner, bool stops) : OutcomeSourceDecorator(inner)
    {
        public override bool RollProc(ProcKey procKey, double chance, SimulationContext ctx, EnemyTarget? target = null)
        {
            if (procKey == BeguilersPresence.EngagedKey) return true;
            if (procKey == BeguilersPresence.BefuddleStopKey || procKey == BeguilersPresence.MirrorImageStopKey) return stops;
            return Inner.RollProc(procKey, chance, ctx, target);
        }

        public override double RollDelay(double maxSeconds, SimulationContext ctx) => 0;
    }

    private readonly record struct Sample(double Time, int Warped, int ClearMinded, double Dodge, double Parry, double Block, double Crit);

    private sealed record Run(List<Sample> Samples, IReadOnlyList<EnemyTarget> Entered, IncomingHitChances Base);

    private static Run Fight(DungeonProfile dungeon, bool stops = false, string hero = "Helena")
    {
        var samples = new List<Sample>();
        Hero? made = null;
        var baseChances = default(IncomingHitChances);
        var simulator = new MonteCarloSimulator(() =>
        {
            var imported = HeroImporter.Import(Build(hero));
            made = imported;
            imported.FightBegun += ctx =>
            {
                ctx.Outcomes = new Rolls(ctx.Outcomes, stops);
                var member = ctx.HeroMember;
                baseChances = new IncomingHitChances(0, ctx.MemberStat(member, StatType.DodgeChance), ctx.MemberStat(member, StatType.ParryChance),
                    ctx.MemberStat(member, StatType.BlockChance), imported.CritChance(ctx.CurrentTime));
                for (var i = 1; i < 200; i++)
                {
                    ctx.ScheduleAt(SimTime.FromSeconds(i * 0.5), c => samples.Add(new Sample(c.CurrentTime.TotalSeconds,
                        imported.Auras.GetStacks(BeguilersPresence.WarpedSenses, c.CurrentTime), imported.Auras.GetStacks(BeguilersPresence.ClearMinded, c.CurrentTime),
                        c.MemberStat(c.HeroMember, StatType.DodgeChance), c.MemberStat(c.HeroMember, StatType.ParryChance),
                        c.MemberStat(c.HeroMember, StatType.BlockChance), imported.CritChance(c.CurrentTime))));
                }
            };
            return imported;
        }, AplParser.ParseScript("actions=attack"));
        simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations: 1, seeds: FightSeeds.Of(1), degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: dungeon) { IncomingDamage = true, Pattern = DamagePattern.None, Deaths = false });
        return new Run(samples, [.. made!.SimContext!.AllEnemies], baseChances);
    }

    [Fact]
    public void The_Affix_Values_Are_The_Game_Data()
    {
        Assert.Equal(33, BeguilersPresence.AffixId);
        Assert.Equal("beguilers_presence", DungeonAffix.ById(33)!.Key);
        Assert.Equal(3378, BeguilersPresence.WarpedSensesEffectId);
        Assert.Equal(15, BeguilersPresence.WarpedSensesDuration);
        Assert.Equal(0.95, BeguilersPresence.WarpedSensesDodgeChance);
        Assert.Equal(0.95, BeguilersPresence.WarpedSensesBlockChance);
        Assert.Equal(0.95, BeguilersPresence.WarpedSensesParryChance);
        Assert.Equal(0.95, BeguilersPresence.WarpedSensesCritChance);
        Assert.Equal(2392, BeguilersPresence.BefuddleAbilityId);
        Assert.Equal(2, BeguilersPresence.BefuddleCastTime);
        Assert.Equal(2391, BeguilersPresence.MirrorImageAbilityId);
        Assert.Equal(4, BeguilersPresence.MirrorImageCastTime);
        Assert.Equal(4, BeguilersPresence.Constants.MirrorImageMinCooldown);
        Assert.Equal(6, BeguilersPresence.Constants.MirrorImageMaxCooldown);
        Assert.Equal(3375, BeguilersPresence.ClearMindedEffectId);
        Assert.Equal(90, BeguilersPresence.ClearMindedDuration);
        Assert.Equal(0.1, BeguilersPresence.ClearMindedHaste);
        Assert.Equal(0.1, BeguilersPresence.ClearMindedCritChance);
        Assert.Equal(0.5, BeguilersPresence.Constants.MaxHealthMultiplier);
        Assert.Equal(4, BeguilersPresence.Constants.MaxNumOfEnemies);
    }

    [Fact]
    public void Each_Stack_Of_Warped_Senses_Lowers_Dodge_Block_Parry_And_Crit_For_Fifteen_Seconds()
    {
        var hero = HeroImporter.Import(Build("Helena"));
        var ctx = new SimulationContext(hero);
        hero.BeginFight(ctx);
        var member = ctx.HeroMember;
        var now = ctx.CurrentTime;
        var dodge = ctx.MemberStat(member, StatType.DodgeChance);
        var parry = ctx.MemberStat(member, StatType.ParryChance);
        var block = ctx.MemberStat(member, StatType.BlockChance);
        var crit = hero.CritChance(now);
        Assert.True(dodge > 0 && parry > 0 && block > 0 && crit > 0);

        hero.Auras.Apply(BeguilersPresence.WarpedSenses, now);
        Assert.Equal(dodge * 0.95, ctx.MemberStat(member, StatType.DodgeChance), 9);
        Assert.Equal(parry * 0.95, ctx.MemberStat(member, StatType.ParryChance), 9);
        Assert.Equal(block * 0.95, ctx.MemberStat(member, StatType.BlockChance), 9);
        Assert.Equal(crit * 0.95, hero.CritChance(now), 9);

        hero.Auras.Apply(BeguilersPresence.WarpedSenses, now);
        Assert.Equal(2, hero.Auras.GetStacks(BeguilersPresence.WarpedSenses, now));
        Assert.Equal(dodge * 0.95 * 0.95, ctx.MemberStat(member, StatType.DodgeChance), 9);
        Assert.Equal(parry * 0.9, ctx.MemberStat(member, StatType.ParryChance), 9);
        Assert.Equal(block * 0.9, ctx.MemberStat(member, StatType.BlockChance), 9);
        Assert.Equal(crit * 0.9, hero.CritChance(now), 9);

        var later = SimTime.FromSeconds(15.1);
        Assert.Equal(0, hero.Auras.GetStacks(BeguilersPresence.WarpedSenses, later));
        Assert.Equal(crit, hero.CritChance(later), 9);

        hero.Auras.Apply(BeguilersPresence.ClearMinded, later);
        Assert.Equal(crit + 0.1, hero.CritChance(later), 9);
    }

    [Fact]
    public void A_Tank_In_A_Trash_Pull_Meets_An_Illusion_Whose_Befuddle_Lowers_Its_Avoidance()
    {
        var run = Fight(Dungeon());
        var illusion = run.Entered.Single(e => e.MaxHealth < run.Entered.Where(o => o.Name == Trash).Max(o => o.MaxHealth));
        var trash = run.Entered.First(e => e.Name == Trash && e != illusion);
        Assert.Equal(Trash, illusion.Name);
        Assert.Equal(trash.MaxHealth * 0.5, illusion.MaxHealth, 6);
        Assert.Equal(BeguilersPresence.IllusionSeconds, illusion.DiesAt.TotalSeconds, 6);

        Assert.All(run.Samples.Where(s => s.Time < 2), s => Assert.Equal(0, s.Warped));
        Assert.All(run.Samples.Where(s => s.Time is > 2 and < 5), s => Assert.Equal(1, s.Warped));
        Assert.All(run.Samples.Where(s => s.Time is > 5 and < 13), s => Assert.Equal(2, s.Warped));
        Assert.All(run.Samples.Where(s => s.Time is > 13 and < 28), s => Assert.Equal(3, s.Warped));
        var under = run.Samples.First(s => s.Time is > 2 and < 5);
        Assert.Equal(run.Base.Dodge * 0.95, under.Dodge, 9);
        Assert.Equal(run.Base.Parry * 0.95, under.Parry, 9);
        Assert.Equal(run.Base.Block * 0.95, under.Block, 9);

        Assert.All(run.Samples.Where(s => s.Time is > 14.7 and < 100), s => Assert.Equal(1, s.ClearMinded));
        Assert.All(run.Samples.Where(s => s.Time > 30.5), s => Assert.Equal(0, s.Warped));
        var after = run.Samples.First(s => s.Time > 30.5);
        Assert.Equal(run.Base.Dodge, after.Dodge, 9);
        Assert.Equal(run.Base.Block, after.Block, 9);
    }

    [Fact]
    public void A_Mirror_Image_Is_A_Copy_Of_Another_Enemy_And_Goes_With_The_Illusion()
    {
        var run = Fight(Dungeon());
        var trash = run.Entered.Where(e => e.Name == Trash).ToList();
        var full = trash.Max(e => e.MaxHealth);
        var images = trash.Where(e => e.MaxHealth == full).Skip(3).ToList();
        Assert.NotEmpty(images);
        Assert.All(images, image =>
        {
            Assert.Equal(0, image.SpiritPointValue);
            Assert.False(image.HasDied);
            Assert.True(image.IsSleeping);
        });
    }

    [Fact]
    public void The_Party_Stops_A_Befuddle_And_The_Illusion_Recasts_Four_Seconds_Later()
    {
        var run = Fight(Dungeon(), stops: true);
        Assert.All(run.Samples, s => Assert.Equal(0, s.Warped));
        Assert.All(run.Samples.Where(s => s.Time is > 14.7 and < 100), s => Assert.Equal(1, s.ClearMinded));
    }

    [Fact]
    public void A_Logged_Illusion_Is_No_Enemy_Of_The_Imported_Dungeon()
    {
        foreach (var path in WholeFightFiles.All())
        {
            var bytes = File.ReadAllBytes(path);
            using var dungeonFight = WholeFight.ToDungeonFight(bytes);
            if (!dungeonFight.RootElement.GetProperty("affixes").EnumerateArray().Any(a => a.GetInt32() == BeguilersPresence.AffixId)) continue;
            using var raw = JsonDocument.Parse(bytes);
            var casters = new HashSet<string>();
            foreach (var logged in raw.RootElement.GetProperty("events").EnumerateArray())
            {
                if (logged.TryGetProperty("abilityGameID", out var ability)
                    && ability.GetInt32() is BeguilersPresence.BefuddleAbilityId or BeguilersPresence.MirrorImageAbilityId
                    && logged.TryGetProperty("sourceID", out var source))
                {
                    casters.Add($"{source.GetInt32()}.{(logged.TryGetProperty("sourceInstance", out var instance) ? instance.GetInt32() : 1)}");
                }
            }
            Assert.NotEmpty(casters);
            foreach (var list in new[] { DungeonFightFile.EnemyContacts, DungeonFightFile.EnemyDeaths })
            {
                Assert.All(dungeonFight.RootElement.GetProperty(list).EnumerateArray(),
                    enemy => Assert.DoesNotContain($"{enemy.GetProperty("id").GetInt32()}.{enemy.GetProperty("instance").GetInt32()}", casters));
            }
        }
    }

    [Fact]
    public void Without_The_Affix_No_Illusion_Comes()
    {
        var run = Fight(Dungeon("ultimatum"));
        Assert.Equal(4, run.Entered.Count);
        Assert.All(run.Samples, s => Assert.Equal(0, s.Warped));
    }
}
