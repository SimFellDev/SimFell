using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// Prickly Vine's log hits (1001440) are a group each: two vines' throws landing in one server frame on two enemies are two
/// groups, where an ID of multi-target hits has them in one.
/// </summary>
public class SylvieVineHitGroupTests
{
    private static LogDamage Hit(int id, double time, int target) => new() { Time = time, AbilityId = id, Target = new UnitRef(target, 1), Amount = 800 };

    [Fact]
    public void Two_Vine_Hits_In_One_Frame_Are_Two_Groups()
    {
        var options = new ReplayOptions();
        Assert.Contains(1001440, options.SingleTargetHitIds);
        var ledger = new HitLedger([Hit(1001440, 10.000, 98), Hit(1001440, 10.001, 99)]);
        Assert.Equal([new UnitRef(98, 1)], ledger.ClaimGroup(1001440, 10.0, options));
        Assert.Equal([new UnitRef(99, 1)], ledger.ClaimGroup(1001440, 10.0, options));
        Assert.Null(ledger.ClaimGroup(1001440, 10.0, options));
    }

    [Fact]
    public void Another_Id_Keeps_Its_Hits_Of_One_Frame_In_One_Group()
    {
        var options = new ReplayOptions();
        var ledger = new HitLedger([Hit(1001474, 10.000, 98), Hit(1001474, 10.001, 99)]);
        Assert.Equal([new UnitRef(98, 1), new UnitRef(99, 1)], ledger.ClaimGroup(1001474, 10.0, options));
        Assert.Null(ledger.ClaimGroup(1001474, 10.0, options));
    }
}
