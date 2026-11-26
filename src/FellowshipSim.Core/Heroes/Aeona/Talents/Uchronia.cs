namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 554: "Each time you spend Chrona, you are granted 1 stack of Uchronia. Once you have 3 stacks of Uchronia your next
/// Oblivion, Amend Fate, or Restore Continuity is Free." Effect 2593, <c>Constants.ResourceToFreeSpenderResourceThreshold</c>
/// stacks; the spender it frees spends every stack and adds none. Combat logs (PFtrX9RZJxmv1QfT fight 2): 133 applications, 266
/// stack gains and 132 removals of 1002593, in threes.
/// </summary>
public partial class Uchronia : Talent
{
    public const int BuffEffectId = 2593;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, maxStacks: Constants.ResourceToFreeSpenderResourceThreshold);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        bool freed = false;
        aeona.FreeChronaSpenders.Add((ctx, spend) =>
        {
            var now = ctx.CurrentTime;
            if (aeona.Auras.GetStacks(Buff, now) < Constants.ResourceToFreeSpenderResourceThreshold) return false;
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
