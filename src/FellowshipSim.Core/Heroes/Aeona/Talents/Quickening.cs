namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class Quickening : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("aeona_quickening");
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
