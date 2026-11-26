namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 19: Shadow Orbs and an Emissary of the Shadow Lord. The run's enemies are unchanged. The Emissary and
/// Shadow's Defeat are no part of a dungeon's text.
/// </summary>
public sealed partial class ShadowLordsTrial : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
