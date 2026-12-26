using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class Bloodcraze : Talent
{
    public const int BuffEffectId = 3222;
    public const int DamageEffectId = 3221;
    public const int Pulses = 2;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId, t.Of<Tuning>().TalentDuration));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var gunde = (Gunde)hero;
        var pulse = new Pulse(gunde);
        var owedInBlood = gunde.GetAbility<OwedInBlood>()!;
        owedInBlood.StackShareLostOnDeath = 0.0;
        owedInBlood.Spent += (ctx, _, stacks) =>
        {
            hero.Auras.Apply(Buff, ctx.CurrentTime);
            var multiplier = 1.0 + Tuned.DamageIncreasePerStack * stacks;
            for (var i = 1; i <= Tuned.Pulses; i++)
            {
                ctx.Schedule(SimTime.FromSeconds(Tuned.Period * i), c =>
                {
                    var targets = c.Outcomes.SelectTargets(pulse.DamageLogId, c.ActiveEnemies, c);
                    if (targets.Count > 0) pulse.DealAoeDamage(c, targets, damageMultiplier: multiplier);
                }, TalentName);
            }
        };
    }

    private sealed class Pulse : Ability
    {
        public Pulse(Gunde owner) : base(owner, LogIds.Effect(DamageEffectId), TalentName)
        {
            var tuned = Tunings.Of<Tuning>();
            BaseCoefficient = tuned.BaseStrengthCoefficient;
            AoeTargetThreshold = tuned.TargetThresholdScaling;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
