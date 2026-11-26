namespace FellowshipSim.Core.Engine;

/// <summary>
/// The party's revival in a healer's dungeon fight (<see cref="DungeonFight"/>): with every member dead, the pull's enemies
/// cast nothing, and every member is alive at full health <see cref="Seconds"/> after the last death. A revived hero keeps
/// <see cref="SpiritShare"/> of its Spirit Points.
/// </summary>
public static class PartyRevival
{
    /// <summary>
    /// Seconds from the last member's death to the party's revival. UNVERIFIED: no fight of the 56 whole-fight files of
    /// data/fights has every member dead at one time (<c>tools/measure-tank-shares.cs</c>; a dead member is alive again at a
    /// <c>resurrect</c> event or at its first event as source with health). The game's team respawn after a wipe
    /// (<c>CRGameModeDungeon.OnTeamRespawnedAfterWipe</c>) is native code with no setting of its delay. The value is the
    /// out-of-combat revive's cast, <c>PlayerAction.Revive.CastingDuration</c> 8.
    /// </summary>
    public const double Seconds = 8;

    /// <summary>The hero's Spirit Points kept at a revive: <c>Hero.Spirit.OnReviveSpiritPointRetainFactor</c> 0.75.</summary>
    public const double SpiritShare = 0.75;
}
