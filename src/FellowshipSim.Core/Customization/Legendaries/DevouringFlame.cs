using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class DevouringFlame : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Ardeos ardeos || ardeos.GetAbility<EngulfingFlames>()?.Dot is not { } engulfing) return;
        hero.TargetDamageMultipliers.Add((target, _) => Math.Pow(Constants.BoostsIncomingDamageDamageMultiplier, ardeos.Dots.Count(target, engulfing)));
    }
}
