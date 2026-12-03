using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class EverlastingSpirit : Legendary
{
    public const int BuffEffectId = 1510;
    public const int PulseEffectId = 2450;
    public const double PulseCoefficientPerStack = 0.10;

    public static readonly AuraDef Buff = AuraDef.Effect("Everlasting Spirit", BuffEffectId, Constants.DamageReductionLessHealDuration);

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<Serenity>() is not { } serenity) return;
        int pulseId = LogIds.Effect(PulseEffectId);
        int stacksConsumed = 0;
        serenity.Soothed += (ctx, stacks) =>
        {
            stacksConsumed = stacks;
            var applied = hero.Auras.Apply(Buff, ctx.CurrentTime);
            var expiry = applied.ExpiresAt;
            ctx.ScheduleAt(expiry, c =>
            {
                if (hero.Auras.Get(Buff, c.CurrentTime) is { } aura && aura.ExpiresAt > expiry) return;
                double coefficient = Constants.DamageReductionLessHealAoeDamageAgilityCoefficient + PulseCoefficientPerStack * stacksConsumed;
                var enemies = c.Outcomes.SelectTargets(pulseId, c.ActiveEnemies, c);
                double threshold = Constants.DamageReductionLessHealAoeDamageTargetCountDamageScalingThreshold;
                double falloff = enemies.Count > threshold ? Math.Sqrt(threshold / enemies.Count) : 1.0;
                for (int i = 0; i < enemies.Count; i++)
                {
                    var enemy = enemies[i];
                    c.ApplyDamage(hero, enemy, pulseId, Name, canCrit: true, x => new SimulationContext.HitNumbers(
                        coefficient * falloff * hero.PrimaryAttribute(x.CurrentTime) * (1.0 + hero.Expertise(x.CurrentTime)) * hero.DamageScale(x.CurrentTime),
                        hero.CritChanceAgainst(enemy, x.CurrentTime), hero.CritMultiplier(x.CurrentTime)));
                }
            }, Name);
        };
    }
}
