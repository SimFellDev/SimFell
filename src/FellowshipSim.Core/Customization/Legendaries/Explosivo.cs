using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class Explosivo : Legendary
{
    public const int DamageEffectId = 3175;
    public const string DamageName = "Apocalypse: Explosivo";
    public const int ExtraCharges = Constants.CastedPlacedAoeTalentAddedChargesMaxCharges - 1;

    public override void Bind(Hero hero)
    {
        if (hero is not Ardeos ardeos || ardeos.GetAbility<Apocalypse>() is not { } apocalypse) return;
        apocalypse.AddCharges(ExtraCharges);
        var burn = new Burn(ardeos);
        apocalypse.Hit += (in DamageContext hit) =>
        {
            if (hit.Amount > 0 && hit.Target != null && hit.SimContext != null)
            {
                ardeos.Dots.Apply(hit.SimContext, burn, hit.Target, pool: hit.Amount * Constants.DirectDamageScale);
            }
        };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is FireBall) hero.ReduceCooldown(apocalypse.Name, SimTime.FromSeconds(Constants.PlacedProjectileAoeTalentCooldownReductionToApocalypseReductionInSeconds), now);
        };
    }

    private sealed class Burn(Ardeos owner)
        : DamageOverTime(owner, DamageEffectId, DamageName, Explosivo.Constants.Period, Explosivo.Constants.Duration, DotStacking.Accumulate);
}
