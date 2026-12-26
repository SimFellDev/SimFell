namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class SunStrike : XavianAbility
{
    public static readonly ProcKey ProcKey = ProcKey.Of("sun_strike_swift_reprieval");

    public const int SunstruckEffectId = 2664;
    public const double SunstruckSeconds = 30.0;
    public const int SunstruckMaxStacks = 10;
    public static readonly AuraDef Sunstruck = AuraDef.Tuned(t => AuraDef.Effect("Sunstruck", SunstruckEffectId,
        t.Of<Tuning>().SunstruckSeconds, t.Of<Tuning>().SunstruckMaxStacks));

    public int ExtraSunstruckOnCrit { get; set; }

    public event Action<SimulationContext, EnemyTarget>? Striking;

    public SunStrike(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().DamageStrengthCoefficient;
        Hit += (in DamageContext hit) =>
        {
            if (hit.IsCrit && ExtraSunstruckOnCrit > 0 && hit.Target is { } struck && struck == _mainTarget)
            {
                struck.Auras.Apply(Sunstruck, hit.Timestamp, stacks: ExtraSunstruckOnCrit);
            }
        };
    }

    private EnemyTarget? _mainTarget;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        if (target is not { IsSleeping: false }) return;
        Striking?.Invoke(ctx, target);
        _mainTarget = target;
        DealDamage(ctx, target);
        _mainTarget = null;
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemiesExcept(target), ctx);
        var nearby = struck.Contains(target) ? struck.Where(e => e != target).ToList() : struck;
        DealToEach(ctx, nearby, Tuned.CleaveTargetCountThreshold, Tuned.CleaveDamageScaler);
        target.Auras.Apply(Sunstruck, ctx.CurrentTime, stacks: 1);
        Owner.TriggerHarmfulEffectApplied(ctx, target);
        if (ctx.Outcomes.RollProc(ProcKey, Tuned.ResourceProcChance, ctx)) Xavian.GrantSwiftReprieval(ctx);
        Xavian.RaiseOffensiveAbilityUsed(ctx, this);
    }
}
