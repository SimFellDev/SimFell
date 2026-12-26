namespace FellowshipSim.Core.Customization.Aspects;

public partial class MartialInitiative : Aspect
{
    public const int BuffEffectId = 2174;
    public const double BuffPrimaryStat = 1.1;
    public const double BuffDamageTaken = 0.85;

    public const double RefreshCarryover = 0.3;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Martial Initiative", BuffEffectId,
        modifiers:
        [
            StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().BuffDamageTaken),
            StatModifier.Increased(StatType.PrimaryAttributeMultiplier, t.Of<Tuning>().BuffPrimaryStat),
        ])
        with { RefreshCarryoverFraction = t.Of<Tuning>().RefreshCarryover });

    public override int Id => AspectId;
    public override string Name => AspectName;

    public override void Bind(Hero hero)
    {
        var fraction = ForRank(Tuned.BuffWeaponCooldownToDurationByRank);
        var buff = hero.Tunings.Aura(Buff);
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != hero.WeaponAbility || cast.Source != null) return;
            hero.Auras.Apply(buff.WithDuration(fraction * cast.Ability.Cooldown.TotalSeconds), cast.Time);
        };
    }
}
