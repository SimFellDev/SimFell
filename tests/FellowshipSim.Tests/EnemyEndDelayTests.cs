using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.CithrelsFall;

namespace FellowshipSim.Tests;

/// <summary>
/// The end delays of creature abilities from their graphs (<see cref="EnemyAbilityTuning.EndDelaySeconds"/>), and Noor's
/// Cold-blooded Twist by its crosses (<see cref="NoorTheBetrayerScript"/>).
/// </summary>
public class EnemyEndDelayTests
{
    [Theory]
    [InlineData(66, 0.87)]   // Coldheart Poison
    [InlineData(720, 1.3)]   // Ice Spike
    [InlineData(734, 0.6)]   // Shattering Barrier
    [InlineData(738, 1.25)]  // Ice Breaker
    [InlineData(748, 1.3)]   // Razor Trap
    [InlineData(750, 1.2)]   // Betrayer's Arrow
    [InlineData(754, 1.2)]   // Calamitous Fracture
    [InlineData(756, 1.5)]   // Shatterstrike
    [InlineData(757, 0.7)]   // Volatile Orb
    [InlineData(2192, 0.3)]  // Twisting Slice
    [InlineData(2197, 1.8)]  // Rabid Leap
    [InlineData(737, 0.0)]   // Slicing Blades: its channel's end is its end
    [InlineData(2042, 0.0)]  // Frenzy: its cast's end is its end
    public void An_Abilitys_End_Delay_Is_Its_Graphs(int abilityId, double seconds) =>
        Assert.Equal(seconds, EnemyAbilityTuning.Logged.EndDelaySeconds(abilityId), 9);

    [Theory]
    [InlineData(1.0, 3, 2.1)]
    [InlineData(0.75, 3, 2.1)]
    [InlineData(0.6, 4, 2.8)]
    [InlineData(0.3, 5, 3.5)]
    [InlineData(0.1, 6, 4.2)]
    public void Noors_Twist_Stays_Active_Through_Its_Crosses_By_Her_Health(double healthShare, int crosses, double seconds)
    {
        Assert.Equal(crosses, NoorTheBetrayerScript.Crosses(healthShare));
        double delay = NoorTheBetrayerScript.CrossDelaySeconds
            + (crosses - 1) * (NoorTheBetrayerScript.OtherCrossCastSeconds + NoorTheBetrayerScript.CrossDelaySeconds)
            + NoorTheBetrayerScript.TwistEndAbilityDelaySeconds;
        Assert.Equal(seconds, delay, 9);
    }

    [Fact]
    public void Slicing_Blades_Channel_Is_Stopped_By_Crowd_Control_In_A_Share_Of_Casts()
    {
        Assert.Equal(0.177, EnemyAbilityTuning.Logged.CrowdControlStopShare(737), 9);
        Assert.Equal(2.9, EnemyAbilityTuning.Logged.CrowdControlStopSeconds(737), 9);
    }

    [Fact]
    public void Noor_Has_A_Script_And_Its_Twist_Holds_Her_At_Full_Health()
    {
        var script = CreatureScript.For(168);
        Assert.IsType<NoorTheBetrayerScript>(script);
        var twist = GameCreatures.ById(168)!.Abilities.Single(s => s.AbilityId == NoorTheBetrayerScript.ColdBloodedTwistId);
        // With no run begun the health share is 1: three crosses.
        Assert.Equal(2.1, script!.EndDelaySeconds(twist), 9);
        Assert.Equal(0, script.EndDelaySeconds(GameCreatures.ById(168)!.Abilities.Single(s => s.AbilityId == 748)));
    }
}
