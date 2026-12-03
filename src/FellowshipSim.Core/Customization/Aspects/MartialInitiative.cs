namespace FellowshipSim.Core.Customization.Aspects;

public partial class MartialInitiative : Aspect
{
    public const int BuffEffectId = 2174;
    public const double BuffPrimaryStat = 1.1;
    public const double BuffDamageTaken = 0.85;

    public const double RefreshCarryover = 0.3;

    public static readonly AuraDef Buff = AuraDef.Effect("Martial Initiative", BuffEffectId,
        modifiers: [StatModifier.More(StatType.IncomingDamageMultiplier, BuffDamageTaken), StatModifier.Increased(StatType.PrimaryAttributeMultiplier, BuffPrimaryStat)])
        with { RefreshCarryoverFraction = RefreshCarryover };

    public override int Id => AspectId;
    public override string Name => AspectName;

    public override void Bind(Hero hero)
    {
        double fraction = ForRank(Constants.BuffWeaponCooldownToDurationByRank);
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != hero.WeaponAbility || cast.Source != null) return;
            hero.Auras.Apply(Buff.WithDuration(fraction * cast.Ability.Cooldown.TotalSeconds), cast.Time);
        };
    }
}
