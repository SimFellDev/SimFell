namespace FellowshipSim.Core.Customization.Aspects;

public partial class VisionsOfGrandeur : Aspect
{
    public const double SpiritPointsPer30sOfCooldown = 2.5;
    public const double CooldownSecondsPerSpiritPointRate = 30.0;

    public override int Id => AspectId;
    public override string Name => AspectName;

    public override void Bind(Hero hero)
    {
        var fraction = ForRank(Tuned.SpiritPointsGainWeaponCooldownFractionByRank);
        hero.OnCastCompleted += (ability, _, _) =>
        {
            if (ability == hero.WeaponAbility && hero.SimContext is { } ctx)
            {
                hero.GainResource(Hero.SpiritPoints,
                    Tuned.SpiritPointsPer30sOfCooldown * ability.Cooldown.TotalSeconds / Tuned.CooldownSecondsPerSpiritPointRate, ctx);
            }
        };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability.Category != AbilityCategory.Spirit || hero.WeaponAbility == null) return;
            hero.ReduceCooldown(hero.WeaponAbility, SimTime.FromSeconds(fraction * hero.WeaponAbility.Cooldown.TotalSeconds), now);
        };
    }
}
