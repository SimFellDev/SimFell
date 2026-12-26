using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class Explosivo : Legendary
{
    public const int DamageEffectId = 3175;
    public const string DamageName = "Apocalypse: Explosivo";

    private int ExtraCharges => Tuned.CastedPlacedAoeTalentAddedChargesMaxCharges - 1;

    public override void Bind(Hero hero)
    {
        if (hero is not Ardeos ardeos || ardeos.GetAbility<Apocalypse>() is not { } apocalypse) return;
        apocalypse.AddCharges(ExtraCharges);
        var burn = new Burn(ardeos);
        apocalypse.Hit += (in DamageContext hit) =>
        {
            if (hit.Amount > 0 && Tuned.Duration > 0 && hit.Target != null && hit.SimContext != null)
            {
                ardeos.Dots.Apply(hit.SimContext, burn, hit.Target, pool: hit.Amount * Tuned.DirectDamageScale);
            }
        };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is FireBall) hero.ReduceCooldown(apocalypse, SimTime.FromSeconds(Tuned.PlacedProjectileAoeTalentCooldownReductionToApocalypseReductionInSeconds), now);
        };
    }

    private sealed class Burn(Ardeos owner)
        : DamageOverTime(owner, DamageEffectId, DamageName, owner.Tunings.Of<Tuning>().Period, owner.Tunings.Of<Tuning>().Duration, DotStacking.Accumulate);
}
