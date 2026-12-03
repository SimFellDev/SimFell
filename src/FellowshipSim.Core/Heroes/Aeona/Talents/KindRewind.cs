namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class KindRewind : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        aeona.TimeShard.Landed += (ctx, target, _) =>
        {
            if (aeona.EchoesOfRuin.Splinters.IsOn(target, ctx))
                aeona.ReduceCooldown(aeona.TemporalBarrage.Name,
                    SimTime.FromSeconds(Constants.CastedSingleTargetProjectileTalentCooldownReductionReductionInSeconds), ctx.CurrentTime);
        };
    }
}
