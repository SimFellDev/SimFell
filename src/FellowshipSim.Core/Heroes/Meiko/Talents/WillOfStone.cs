using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class WillOfStone : Talent
{

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<ShatterEarth>() is not { } shatterEarth || hero.GetAbility<SpiritedVortex>() is not { } vortex) return;
        shatterEarth.Slammed += (ctx, target) =>
        {
            hero.Auras.Apply(DoublePalmStrike.Buff, ctx.CurrentTime);
            vortex.Activate(ctx, target);
        };
    }
}
