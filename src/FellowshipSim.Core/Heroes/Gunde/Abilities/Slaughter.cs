namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class Slaughter : GundeAbility
{
    public const int DotEffectId = 3237;

    public static readonly AuraDef Dot = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, DotEffectId, t.Of<Tuning>().DotDuration));

    private readonly double _openWoundsDamage;

    public event Action<SimulationContext, int>? Consumed;

    public Slaughter(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        DamageLogId = LogIds.Effect(DotEffectId);
        _openWoundsDamage = Tunings.Of<Rupture.Tuning>().OpenWoundsSlaughterDamage;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var rend = Gunde.Rend;
        var withRend = ctx.ActiveEnemies.Where(rend.IsOn).ToList();
        if (withRend.Count == 0) return;
        var stacks = 0;
        foreach (var enemy in ctx.Outcomes.SelectTargets(DamageLogId, withRend, ctx))
        {
            if (!rend.IsOn(enemy)) continue;
            stacks += enemy.Auras.GetStacks(Rend.Debuff, ctx.CurrentTime);
            var consumed = rend.Consume(ctx, enemy);
            var multiplier = Tuned.DotAccDotToNewDotScaler;
            if (enemy.Auras.HasAura(Rupture.OpenWounds, ctx.CurrentTime))
            {
                multiplier *= _openWoundsDamage;
                enemy.Auras.Remove(Rupture.OpenWounds, ctx.CurrentTime);
            }
            Bleed(ctx, enemy, consumed * multiplier);
        }
        if (stacks > 0) Consumed?.Invoke(ctx, stacks);
    }

    private void Bleed(SimulationContext ctx, EnemyTarget enemy, double damage)
    {
        if (damage <= 0.0) return;
        var ticks = (int)Math.Floor((Tuned.DotDuration + Tolerance.Rounding) / Tuned.DotPeriod);
        if (ticks <= 0) return;
        enemy.Auras.Apply(Dot, ctx.CurrentTime);
        var perTick = damage / ticks;
        var fired = 0;
        PeriodicEffect.Begin(ctx, Name, Tuned.DotDuration, Tuned.DotPeriod, tickOnStart: false, partialFinalTick: false,
            onTick: (c, _) =>
            {
                fired++;
                if (enemy.IsSleeping) return;
                c.ApplyDamage(Owner, enemy, perTick * enemy.Auras.Fold(StatType.IncomingDamageMultiplier, 1.0, c.CurrentTime), DamageLogId, TallyName, canCrit: false, 0.0, 1.0);
                Gunde.CheckSunderedFlesh(c, enemy, Math.Max(0, ticks - fired) * perTick);
            },
            onEnd: (c, _) => enemy.Auras.Remove(Dot, c.CurrentTime),
            damageLogId: DamageLogId, target: enemy);
    }
}
