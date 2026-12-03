using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons.Affixes;

public sealed partial class EiraTheWhiteWitch : DungeonAffix
{
    public const int WinterRuneShieldEffectId = 2491;

    public const double WinterRuneShieldIncomingDamageMultiplier = 0.5;

    public static readonly AuraDef BoonShield = AuraDef.Effect("The White Witch's Boon: Shield", TheWhiteWitchsBoonShieldEffectId,
        TheWhiteWitchsBoonShieldDuration, modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, WinterRuneShieldIncomingDamageMultiplier));

    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
