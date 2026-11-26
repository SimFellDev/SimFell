namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 540: "Your Time Shard has a 25% chance to grant you Quickening, causing your next Flash Revision to be Free,
/// Instant Cast, and it does not apply Stagger." Each Time Shard hit rolls <c>Constants.ProcChance</c> for a stack of effect
/// 2674 (<c>Constants.MaxProcs</c> at most), which the next Flash Revision spends. UNVERIFIED: no slice has the talent.
/// </summary>
public partial class Quickening : Talent
{
    public const string ProcKey = "aeona_quickening";
    public const int BuffEffectId = 2674;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, maxStacks: Constants.MaxProcs) with { IsProc = true };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        aeona.TimeShard.Landed += (ctx, target, _) =>
        {
            if (ctx.Outcomes.RollProc(ProcKey, Constants.ProcChance, ctx, target)) aeona.Auras.Apply(Buff, ctx.CurrentTime, Constants.ProcsPerHit);
        };
        aeona.FlashRevision.Quickened = now => aeona.Auras.GetStacks(Buff, now) > 0;
        aeona.FlashRevision.QuickenedCast += ctx => aeona.Auras.ConsumeStack(Buff, ctx.CurrentTime);
    }
}
