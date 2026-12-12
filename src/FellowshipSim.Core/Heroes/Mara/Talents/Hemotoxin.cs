using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class Hemotoxin : Talent
{
    public const int PoisonEffectId = 2337;
    public const int BurstEffectId = 2338;
    public const int MaxStacks = 3;
    public static readonly ProcKey ProcKey = ProcKey.Of("hemotoxin");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var mara = (Mara)hero;
        var poison = new Poison(mara);
        var burst = new Burst(mara);
        mara.PoisonDamageIds.UnionWith([poison.DamageLogId, burst.DamageLogId]);
        mara.Register(poison.Debuff);

        void Roll(SimulationContext ctx, EnemyTarget target)
        {
            if (ctx.Outcomes.RollProc(ProcKey, Constants.ExplosivePoisonChance, ctx, target)) poison.AddStack(ctx, target);
        }
        foreach (var backstab in mara.Abilities.OfType<Backstab>()) backstab.Struck += Roll;
        if (mara.GetAbility<WidowsBite>() is { } widowsBite) widowsBite.Struck += Roll;
        if (mara.GetAbility<Attack>() is { } attack) attack.Swung += Roll;

        if (mara.GetAbility<HemorrhagingStrike>() is not { } strike) return;
        strike.Struck += (ctx, target, points) =>
        {
            if (!poison.ConsumeStack(ctx, target)) return;
            var hemorrhage = mara.Hemorrhage;
            var bleed = hemorrhage.TickDamage(ctx, target) * hemorrhage.TicksIn(HemorrhagingStrike.BleedSeconds(points), ctx.CurrentTime);
            burst.Strike(ctx, target, bleed * Constants.BleedToPoisonDamageMultiplier);
            var nearby = ctx.ActiveEnemiesExcept(target);
            if (nearby.Count == 0) return;
            var falloff = nearby.Count > Constants.TargetScalingThreshold ? Math.Sqrt((double)Constants.TargetScalingThreshold / nearby.Count) : 1.0;
            foreach (var enemy in nearby) burst.Strike(ctx, enemy, bleed * Constants.AreaDamageMultiplier * falloff);
        };
    }

    private sealed class Poison : MaraDot
    {
        public Poison(Mara owner) : base(owner, PoisonEffectId, TalentName, Constants.ExplosivePoisonPoisonAgilityCoefficient, Constants.ExplosivePoisonPoisonTickInterval, Constants.ExplosivePoisonPoisonDuration)
        {
            DamageOverTime = true;
        }

        public void AddStack(SimulationContext ctx, EnemyTarget target) => ApplyStack(ctx, target, MaxStacks);
    }

    private sealed class Burst : MaraAbility
    {
        public Burst(Mara owner) : base(owner, LogIds.Effect(BurstEffectId), TalentName) { }

        public void Strike(SimulationContext ctx, EnemyTarget target, double damage) =>
            ctx.ApplyDamage(Owner, target, damage, DamageLogId, TallyName, canCrit: true, Owner.CritChanceAgainst(target, ctx.CurrentTime),
                CritMultiplierAt(ctx.CurrentTime));

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
