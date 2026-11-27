using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// The log's casts of Temporal Barrage (1926) and Twilight Skybolt (156) with target -1, each told apart by its ability's
/// first event: a heal alone heals, a hit (with Temporal Barrage's Relay heal in its frame) damages. The events are
/// PFtrX9RZJxmv1QfT fight 2's (player 22).
/// </summary>
public class LoggedHealCastsTests
{
    private static ReplayCommand Cast(double time, int abilityId) =>
        new() { Time = time, Kind = CommandKind.Cast, AbilityId = abilityId, Target = new UnitRef(-1, 1) };

    private static LogDamage Hit(double time, int abilityId) =>
        new() { Time = time, AbilityId = abilityId, Target = new UnitRef(12, 1), Amount = 697 };

    private static LogHeal Heal(double time, int abilityId, int target) =>
        new() { Time = time, AbilityId = abilityId, Source = 22, Target = target, Amount = 767 };

    private static ReplayScript Script(List<ReplayCommand> casts, List<LogDamage> hits, List<LogHeal> heals) => new()
    {
        Player = new ReplayPlayer { Id = 22, Hero = "Aeona" },
        Commands = casts,
        Observations = new ReplayObservations { Damage = hits, Heals = heals },
    };

    [Fact]
    public void A_Barrage_Whose_First_Bolt_Heals_Alone_Heals_And_One_With_A_Hit_Damages()
    {
        var damaging = Cast(16.001, 1926);
        var healing = Cast(247.286, 1926);
        var script = Script([damaging, healing],
            // 16.270: the Relay heal of 767 in the frame of the 697 hit.
            [Hit(16.270, 1926), Hit(16.704, 1926)],
            [Heal(16.270, 1926, 5), Heal(16.704, 1926, 5), Heal(247.700, 1926, 4), Heal(248.000, 1926, 4)]);

        Assert.Null(LoggedHealCasts.HealedPlayer(script, damaging, 0.005));
        Assert.Equal(4, LoggedHealCasts.HealedPlayer(script, healing, 0.005));
    }

    [Fact]
    public void A_Skybolt_Heals_Only_With_A_Heal_Before_Its_Next_Cast()
    {
        var healing = Cast(415.711, 156);
        var damaging = Cast(433.000, 156);
        var lone = Cast(600.000, 156);
        var script = Script([healing, damaging, lone],
            [Hit(433.001, 156)],
            [Heal(415.712, 156, 4)]);

        Assert.Equal(4, LoggedHealCasts.HealedPlayer(script, healing, 0.005));
        Assert.Null(LoggedHealCasts.HealedPlayer(script, damaging, 0.005));
        Assert.Null(LoggedHealCasts.HealedPlayer(script, lone, 0.005));
    }
}
