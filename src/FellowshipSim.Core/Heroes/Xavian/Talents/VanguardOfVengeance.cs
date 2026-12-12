namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class VanguardOfVengeance : Talent
{
    public const int BuffEffectId = 2652;
    public const int CounterAttackEffectId = 2651;
    public static readonly ProcKey CounterAttackProcKey = ProcKey.Of("counter_attack");
    public static readonly ProcKey StackProcKey = ProcKey.Of("vanguard_of_vengeance_parry");

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.BuffDuration, Constants.BuffStackCap,
        StatModifier.Add(StatType.Spirit, Constants.BuffAdditionalSpiritPerStack));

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
        xavian.Parried += (ctx, enemy) =>
        {
            Stack(ctx, enemy);
            Counter(ctx, enemy);
        };
        hero.PassiveAuras.Add(Parry);
    }

    private sealed class CounterAttack : Ability
    {
        public CounterAttack(Xavian owner) : base(owner, LogIds.Effect(CounterAttackEffectId), "Counter-Attack")
        {
            BaseCoefficient = Constants.DamageStrengthCoefficient;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
