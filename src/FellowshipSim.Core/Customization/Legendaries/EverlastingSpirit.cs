using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class EverlastingSpirit : Legendary
{
    public const int BuffEffectId = 1510;
    public const int PulseEffectId = 2450;

    public static readonly AuraDef Buff = AuraDef.Effect("Everlasting Spirit", BuffEffectId, Constants.InstantSelfDefensiveTalentDamageReductionLessHealDuration);

    public static int PulseLogId => LogIds.Effect(PulseEffectId);

    private readonly TallyName _pulseName;

    public EverlastingSpirit() => _pulseName = TallyName.Of(Name);

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<Serenity>() is not { } serenity) return;
        serenity.Soothed += (ctx, stacks) =>
        {
            var taken = 1.0 - Constants.InstantSelfDefensiveTalentDamageReductionLessHealDamageMultiplierPerStack * stacks;
            hero.Auras.Apply(Buff.WithModifiers(StatModifier.More(StatType.IncomingDamageMultiplier, taken)), ctx.CurrentTime);
            Pulse(ctx, hero, Constants.AgilityCoefficient * (1.0 + Constants.AgilityCoefficientMultiplierPerStack * stacks));
        };
    }

    private void Pulse(SimulationContext ctx, Hero hero, double coefficient)
    {
        var enemies = ctx.Outcomes.SelectTargets(PulseLogId, ctx.ActiveEnemies, ctx);
        double threshold = Constants.TargetCountDamageScalingThreshold;
        var falloff = enemies.Count > threshold ? Math.Sqrt(threshold / enemies.Count) : 1.0;
        for (var i = 0; i < enemies.Count; i++)
        {
            var enemy = enemies[i];
            ctx.ApplyDamage(hero, enemy, PulseLogId, _pulseName, canCrit: true, x => new SimulationContext.HitNumbers(
                coefficient * falloff * hero.PrimaryAttribute(x.CurrentTime) * (1.0 + hero.Expertise(x.CurrentTime)) * hero.DamageScale(x.CurrentTime),
                hero.CritChanceAgainst(enemy, x.CurrentTime), hero.CritMultiplier(x.CurrentTime)));
        }
    }
}
