namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class ChronaTap : Talent
{
    public const int BuffEffectId = 2588;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.SpendersToManaRegenDuration,
        Constants.SpendersToManaRegenMaxStacks);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var stacks = 0;
        var tap = 0;
        var end = SimTime.Zero;
        SimulationContext? fight = null;
        aeona.ChronaSpent += (ctx, _) =>
        {
            var now = ctx.CurrentTime;
            if (fight == ctx && stacks > 0 && now < end)
            {
                stacks = Math.Min(Constants.SpendersToManaRegenMaxStacks, stacks + 1);
                aeona.Auras.Apply(Buff.WithDuration((end - now).TotalSeconds), now, setStacks: stacks);
                return;
            }
            fight = ctx;
            stacks = 1;
            end = now + SimTime.FromSeconds(Constants.SpendersToManaRegenDuration);
            aeona.Auras.Apply(Buff, now);
            var mine = ++tap;
            ctx.ScheduleAt(end, c =>
            {
                if (mine != tap) return;
                aeona.GainMana(c, Constants.TalentSpendersToManaRegenManaRegenMultiplier * Aeona.Mana.Max * stacks);
                stacks = 0;
            }, TalentName);
        };
    }
}
