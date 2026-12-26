namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class Uchronia : Talent
{
    public const int BuffEffectId = 2593;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        maxStacks: t.Of<Tuning>().ResourceToFreeSpenderResourceThreshold));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var freed = false;
        aeona.FreeChronaSpenders.Add((ctx, spend) =>
        {
            var now = ctx.CurrentTime;
            if (aeona.Auras.GetStacks(Buff, now) < Tuned.ResourceToFreeSpenderResourceThreshold) return false;
            if (spend)
            {
                aeona.Auras.Remove(Buff, now);
                freed = true;
            }
            return true;
        });
        aeona.ChronaSpent += (ctx, _) =>
        {
            if (freed) freed = false;
            else aeona.Auras.Apply(Buff, ctx.CurrentTime);
        };
    }
}
