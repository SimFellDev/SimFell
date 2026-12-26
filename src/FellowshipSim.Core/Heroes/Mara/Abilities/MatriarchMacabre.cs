namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class MatriarchMacabre : MaraAbility
{
    public const int BuffEffectId = 2039;
    public const int Clones = 2;
    public const double ClonePower = 0.5;
    public const double CloneDelaySeconds = 0.335;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Matriarch Macabre", BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.More(StatType.DamageScale, t.Of<Tuning>().DamageIncreaseBuffDamageScaler)));

    public static string CloneHitName(string abilityName) => abilityName + " (shadowy clone)";

    public MatriarchMacabre(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        IgnoresGcd = true;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var points = Owner.ResourceAmount(Hero.SpiritPoints);
        if (points < Owner.SpiritAbilityCost)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {Owner.SpiritAbilityCost:0} Spirit Points (have {points:0.#})" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Mara;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        hero.Auras.Apply(Buff, ctx.CurrentTime);
    }

    public readonly record struct CloneCast(MaraAbility Attack, SimulationContext.HitNumbers Numbers, bool MaidenOfDeathActive);

    public CloneCast KeepCast(MaraAbility attack, SimulationContext ctx, double damageMultiplier, double critChance) =>
        new(attack, attack.NumbersNow(ctx, null, damageMultiplier * Tuned.ClonePower, critChance), Mara.Auras.HasAura(MaidenOfDeath.Buff, ctx.CurrentTime));

    public SimulationContext.HitNumbers StrikeNumbers(SimulationContext ctx, CloneCast cast, EnemyTarget enemy)
    {
        var now = ctx.CurrentTime;
        var against = Mara.DamageMultiplierAgainst(enemy, now);
        var maidenNow = Mara.Auras.HasAura(MaidenOfDeath.Buff, now);
        if (maidenNow != cast.MaidenOfDeathActive)
        {
            var maiden = Mara.GetAbility<MaidenOfDeath>()!.DamageAgainst(enemy);
            against = !maidenNow ? against * maiden : maiden > 0 ? against / maiden : 0.0;
        }
        foreach (var multiplier in cast.Attack.TargetMultipliers) against *= multiplier(enemy, ctx);
        var numbers = cast.Numbers;
        return numbers with
        {
            BaseDamage = numbers.BaseDamage * against,
            CritChance = numbers.CritChance + Mara.CritChanceAgainst(enemy, now) - Mara.CritChance(now),
        };
    }

    public void Imitate(SimulationContext ctx, int hits, Action<SimulationContext, double> strike)
    {
        if (!Mara.Auras.HasAura(Buff, ctx.CurrentTime)) return;
        var sweep = Math.Max(0, hits - 1) * PeriodicEffect.ServerFrameSeconds;
        for (var clone = 0; clone < Tuned.Clones; clone++)
        {
            var delay = Tuned.CloneDelaySeconds * (clone + 1) + sweep * clone;
            ctx.Schedule(SimTime.FromSeconds(delay), c => strike(c, Tuned.ClonePower), "Shadowy clone");
        }
    }
}
