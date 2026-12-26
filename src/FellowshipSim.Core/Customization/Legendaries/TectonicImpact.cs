using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class TectonicImpact : Legendary
{
    public const double TargetThreshold = 1;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<EarthfistBarrage>() is not { } barrage) return;
        barrage.UppercutMultiplier *= Tuned.FinalHitSpendChargeDamageMultiplier;
        barrage.ExplosionTargetThreshold = Tuned.TargetThreshold;
    }
}
