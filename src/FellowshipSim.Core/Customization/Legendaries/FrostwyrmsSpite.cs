using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class FrostwyrmsSpite : Legendary
{
    public const int BuffEffectId = 2264;
    public const int DamageEffectId = 2265;
    public const string DamageName = "Frostwyrm's Spite";
    private static readonly TallyName DamageTallyName = TallyName.Of(DamageName);

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Frostwyrm's Spite", BuffEffectId,
        t.Of<Tuning>().StackBuffForInstantSingleDamageBuffDuration, t.Of<Tuning>().StackBuffForInstantSingleDamageMaxNumStacks));

    public override void Bind(Hero hero)
    {
        if (hero is not Rime rime) return;
        var coldSnap = rime.GetAbility<ColdSnap>();
        if (coldSnap == null) return;
        var consumed = 0;

        hero.OnChannelTick += (ability, _, _, ctx) =>
        {
            if (ability is FreezingTorrent && Tuned.StackBuffForInstantSingleDamageMaxNumStacks > 0) hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != coldSnap) return;
            consumed = hero.Auras.GetStacks(Buff, cast.Time);
            if (consumed == 0) return;
            hero.Auras.Remove(Buff, cast.Time);
            cast.DamageMultiplier *= DamageMultiplier(consumed);
        };
        hero.OnCastCompleted += (ability, target, _) =>
        {
            if (ability != coldSnap || consumed == 0 || target == null || hero.SimContext is not { } ctx) return;
            var stacks = consumed;
            consumed = 0;
            var selected = ctx.Outcomes.SelectTargets(LogIds.Effect(DamageEffectId), ctx.ActiveEnemiesExcept(target), ctx);
            var struck = Math.Min(stacks, selected.Count);
            double threshold = Tuned.StackBuffForInstantSingleDamageTargetCountThreshold;
            var falloff = struck > threshold ? Math.Sqrt(threshold / struck) : 1.0;
            for (var i = 0; i < struck; i++)
            {
                coldSnap.DealDamage(ctx, selected[i], damageMultiplier: DamageMultiplier(stacks) * falloff,
                    overrideName: DamageTallyName, overrideId: LogIds.Effect(DamageEffectId));
            }
        };
    }

    private double DamageMultiplier(int stacks) => 1.0 + Tuned.StackBuffForInstantSingleDamageInstantSingleDamageDamagePerStack * stacks;
}
