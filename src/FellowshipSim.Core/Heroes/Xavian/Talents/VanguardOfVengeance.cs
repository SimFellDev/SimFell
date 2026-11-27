namespace FellowshipSim.Core.Heroes.Xavian.Talents;

/// <summary>
/// Talent 580: "Each time you Parry an attack you automatically counter-attack that enemy for 116% Strength physical
/// damage and gain 0.5% Mana. Each successful Parry also grants you the Vanguard of Vengeance buff for 20 seconds, stacking
/// up to 20 times - increasing your Spirit by +0.5% per stack. Your Parry chance is increased by +10%." Effect 2652 (20s,
/// 20 stacks, Spirit +0.005 each); the counter-attack is ability 1909 (93% of Strength, spread 0.2; Mana 0.5% of the
/// maximum, Sune.Talent.ParryCounterAttack.ManaGain), logged as effect 2651. A Parry triggers both, so they are defensive
/// procs: a replay fires the counter-attack at each logged Counter-Attack and a stack at each stack the log gains.
/// </summary>
public partial class VanguardOfVengeance : Talent
{
    public const int BuffEffectId = 2652;
    public const int CounterAttackEffectId = 2651;
    public const string CounterAttackProcKey = "counter_attack";
    public const string StackProcKey = "vanguard_of_vengeance_parry";

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.BuffDuration, Constants.BuffStackCap,
        StatModifier.Add(StatType.Spirit, Constants.BuffAdditionalSpiritPerStack));

    /// <summary>
    /// Effect 2654 (<c>GE_Sune_Talent_IncreasedParryChance_Buff</c>, a passive effect of <c>CAA_Talent_Sune_Talent13</c>): Parry
    /// chance + <see cref="Constants.IncreasedParryChanceIncrease"/>, Additive.
    /// </summary>
    public static readonly AuraDef Parry = AuraDef.Effect("Vanguard of Vengeance: Parry", 2654,
        modifiers: StatModifier.Add(StatType.ParryChance, Constants.IncreasedParryChanceIncrease));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var xavian = (Xavian)hero;
        var counter = new CounterAttack(xavian);
        void Stack(SimulationContext ctx, EnemyTarget? _) => hero.Auras.Apply(Buff, ctx.CurrentTime);
        void Counter(SimulationContext ctx, EnemyTarget? enemy)
        {
            if (enemy is not { IsSleeping: false }) return;
            counter.DealDamage(ctx, enemy);
            xavian.GainMana(Xavian.HeroMaxMana * Constants.ManaGain, ctx, enemy);
        }
        hero.AddDefensiveProc(StackProcKey, Stack);
        hero.AddDefensiveProc(CounterAttackProcKey, Counter);
        // Combat logs (16 Xavian players): 14,407 Counter-Attack hits against 14,407 Parries, one for each.
        xavian.Parried += (ctx, enemy) =>
        {
            Stack(ctx, enemy);
            Counter(ctx, enemy);
        };
        hero.PassiveAuras.Add(Parry);
    }

    /// <summary>The counter-attack's damage.</summary>
    private sealed class CounterAttack : Ability
    {
        public CounterAttack(Xavian owner) : base(owner, LogIds.Effect(CounterAttackEffectId), "Counter-Attack")
        {
            BaseCoefficient = Constants.DamageStrengthCoefficient;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
