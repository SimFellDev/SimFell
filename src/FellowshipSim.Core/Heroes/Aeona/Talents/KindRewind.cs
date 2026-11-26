namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 613: "Your Time Shard reduces the cooldown of Temporal Barrage by 2 seconds when cast toward an enemy with Echoes of
/// Ruin active." Each Time Shard hit on an enemy with Echoes of Ruin's damage over time takes
/// <c>Constants.CastedSingleTargetProjectileTalentCooldownReductionReductionInSeconds</c> off Temporal Barrage's cooldown.
/// UNVERIFIED: no slice has the talent.
/// </summary>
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
