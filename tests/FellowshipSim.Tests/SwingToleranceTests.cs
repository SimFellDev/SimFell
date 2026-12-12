using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class SwingToleranceTests
{
    private static ReplayResult Replay(string hero, int abilityId, string ability, params double[] times)
    {
        var character = new CharacterBuild { Hero = hero, PrimaryStat = 1000 };
        var script = new ReplayScript
        {
            Schema = ReplayScript.SchemaVersion,
            ReportCode = "test",
            FightId = 1,
            FightName = "Test",
            DurationSeconds = 60,
            Player = new ReplayPlayer { Id = 1, Name = "Tester", Hero = hero },
            Character = character,
            Commands =
            [
                new ReplayCommand { Time = 0.5, Kind = CommandKind.EnemyArise, Enemy = new UnitRef(100, 1), Name = "Dummy", MaxHp = 1e9, Hp = 1e9 },
                .. times.Select(t => new ReplayCommand { Time = t, Kind = CommandKind.Cast, AbilityId = abilityId, AbilityName = ability, Target = new UnitRef(100, 1) }),
            ],
        };
        return new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
    }

    private static double Haste(string hero) =>
        HeroImporter.Import(new CharacterBuild { Hero = hero, PrimaryStat = 1000 }).GetHaste(SimTime.Zero);

    [Theory]
    [InlineData(0.030, 0)]
    [InlineData(0.040, 1)]
    public void A_Swing_A_Server_Frame_Early_Is_Not_Forced(double early, int forced)
    {
        var swing = 2.5 / (1.0 + Haste("Helena"));
        Assert.Equal(forced, Replay("Helena", 978, "Attack", 1.0, 1.0 + swing - early).ForcedCasts.Count);
    }

    [Fact]
    public void An_Early_Swing_Starts_The_Next_Swings_Time()
    {
        var swing = 2.5 / (1.0 + Haste("Helena"));
        var second = 1.0 + swing - 0.030;

        Assert.Empty(Replay("Helena", 978, "Attack", 1.0, second, second + swing - 0.030).ForcedCasts);
        Assert.Single(Replay("Helena", 978, "Attack", 1.0, second, second + swing - 0.100).ForcedCasts);
    }

    [Fact]
    public void Another_Ability_A_Server_Frame_Early_Is_Forced()
    {
        Assert.Single(Replay("Helena", 976, "Bash", 1.0, 13.0 - 0.030).ForcedCasts);
        Assert.Empty(Replay("Helena", 976, "Bash", 1.0, 13.1).ForcedCasts);
    }

    [Fact]
    public void A_Synced_Wayfarer_Has_Its_Ranks_Haste()
    {
        var build = new CharacterBuild { Hero = "Helena", PrimaryStat = 1000 };
        build.Glyphs.Add(new BuildEntry(703, 4));
        var def = ModeledAuras.Defs(HeroImporter.Import(build))[1003184];

        var haste = Assert.Single(def.Modifiers);
        Assert.Equal(StatType.Haste, haste.Type);
        Assert.Equal(0.25, haste.Value);
    }
}
