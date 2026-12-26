namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class ChronaTap : Talent
{
    public const int BuffEffectId = 2588;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        t.Of<Tuning>().SpendersToManaRegenDuration, t.Of<Tuning>().SpendersToManaRegenMaxStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var buff = hero.Tunings.Aura(Buff);
        var stacks = 0;
        var tap = 0;
        var end = SimTime.Zero;
        SimulationContext? fight = null;
        aeona.ChronaSpent += (ctx, _) =>
        {
            var now = ctx.CurrentTime;
            if (fight == ctx && stacks > 0 && now < end)
            {
                stacks = Math.Min(Tuned.SpendersToManaRegenMaxStacks, stacks + 1);
                aeona.Auras.Apply(buff.WithDuration((end - now).TotalSeconds), now, setStacks: stacks);
                return;
            }
            fight = ctx;
            stacks = 1;
            end = now + SimTime.FromSeconds(Tuned.SpendersToManaRegenDuration);
            aeona.Auras.Apply(Buff, now);
            var mine = ++tap;
            ctx.ScheduleAt(end, c =>
            {
                if (mine != tap) return;
                aeona.GainMana(c, Tuned.TalentSpendersToManaRegenManaRegenMultiplier * aeona.ManaMax * stacks);
                stacks = 0;
            }, TalentName);
        };
    }
}
