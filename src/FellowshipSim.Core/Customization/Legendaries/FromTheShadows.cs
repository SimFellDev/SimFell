using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class FromTheShadows : Legendary
{
    public const int CloneComboPoints = 6;
    public const double ClonePower = 1.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("from_the_shadows");

    public override void Bind(Hero hero)
    {
        if (hero is not Mara mara || mara.GetAbility<QueensFang>() is not { } queensFang) return;
        mara.Hemorrhage.ApplicationPeriodMultipliers.Add(Tuned.TickPeriodMultiplier);
        hero.OnDamageDealt += (in hit) =>
        {
            if (hit.Amount <= 0 || hit.Target is not { } target || hit.SimContext is not { } ctx || !mara.Hemorrhage.IsOn(target, ctx)) return;
            if (ctx.Outcomes.RollProc(ProcKey, Tuned.ActivationChancePerTarget, ctx, target)) queensFang.CloneStrike(ctx, target, Tuned.CloneComboPoints, Tuned.ClonePower);
        };
    }
}
