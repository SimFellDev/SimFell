namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 539: "Each time you use Chrona you gain 1 stack of Chrona Tap for 9 seconds, up to 10 stacks. Chrona Tap replenishes
/// 1.3% of your Maximum Mana per stack when it expires. The duration is not refreshed when stacks are added." Effect 2588:
/// <c>Constants.SpendersToManaRegenDuration</c> s from its first stack, <c>Constants.SpendersToManaRegenMaxStacks</c> stacks, and
/// at its end <c>Constants.TalentSpendersToManaRegenManaRegenMultiplier</c> of max Mana a stack. Combat logs
/// (PFtrX9RZJxmv1QfT fight 2): 107 applications, 424 stack gains and 107 removals of 1002588.
/// </summary>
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
        int stacks = 0, tap = 0;
        SimTime end = SimTime.Zero;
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
            int mine = ++tap;
            ctx.ScheduleAt(end, c =>
            {
                if (mine != tap) return;
                aeona.GainMana(c, Constants.TalentSpendersToManaRegenManaRegenMultiplier * Aeona.Mana.Max * stacks);
                stacks = 0;
            }, TalentName);
        };
    }
}
