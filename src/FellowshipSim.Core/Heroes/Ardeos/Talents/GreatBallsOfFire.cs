using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class GreatBallsOfFire : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var fireBall = hero.GetAbility<FireBall>();
        if (fireBall == null) return;
        fireBall.AddDamageMultiplier(Constants.PlacedProjectileAoeDamageBonusDirectDamageScale);
        fireBall.DotFraction += Constants.PlacedProjectileAoeDamageBonusDamageToDotTransferIncrease;
    }
}
