using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class Burstbolter : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var burstingIce = hero.GetAbility<BurstingIce>();
        burstingIce?.AddDamageMultiplier(Constants.IncreasedCastedDebuffAoeDamageDamageDamageScaler);
        var frostBolt = hero.GetAbility<FrostBolt>();
        if (frostBolt != null && burstingIce != null)
        {
            frostBolt.Landed += (ctx, target, dealt) =>
            {
                if (dealt > 0.0) burstingIce.DealPulse(ctx, target);
            };
        }
    }
}
