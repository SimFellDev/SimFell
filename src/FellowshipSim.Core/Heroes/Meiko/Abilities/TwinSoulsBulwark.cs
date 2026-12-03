namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class TwinSoulsBulwark : MeikoAbility
{
    public const int BuffEffectId = 1491;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, Constants.GMMCMeikoTauntTotemDurationC);

    private double _siblingHealth;
    private SimTime _siblingEnd;
    private SimulationContext? _bound;

    public event Action<SimulationContext, double>? SiblingHit;

    public event Action<SimulationContext>? SiblingDestroyed;

    public double SiblingMaxHealth { get; private set; }

    public double SiblingHealth => _siblingHealth;

    public double SiblingScale { get; set; } = 1.0;

    public double SiblingHealthFor(double maxHealth, SimTime now) => maxHealth
        * (1.0 + Constants.TotemHealthTotalSecondaryStatModifier * (Owner.CritChance(now) + Owner.GetHaste(now) + Owner.Expertise(now) + Owner.SpiritPercent(now)));

    public TwinSoulsBulwark(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        owner.OnIncomingHit += TakeHit;
        owner.Auras.OnRemoved += (aura, time) =>
        {
            if (aura.Def.LogId != Buff.LogId || Owner.FollowsLog || _bound is not { } ctx) return;
            double left = _siblingHealth;
            _siblingHealth = 0;
            SiblingEnded?.Invoke(ctx, time, left);
        };
    }

    public event Action<SimulationContext, SimTime, double>? SiblingEnded;

    public bool SiblingActive(SimTime now) => _siblingHealth > 0 && now < _siblingEnd;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        double seconds = Constants.GMMCMeikoTauntTotemDurationC * SiblingScale;
        Owner.Auras.Apply(SiblingScale == 1.0 ? Buff : Buff with { Duration = SimTime.FromSeconds(seconds) }, ctx.CurrentTime);
        if (Owner.FollowsLog) return;
        if (!ReferenceEquals(_bound, ctx))
        {
            _bound = ctx;
            ctx.HeroMember.IncomingDamageFactors += (_, _) => _tookHit ? 0.0 : 1.0;
        }
        SiblingMaxHealth = SiblingHealthFor(ctx.HeroMember.Health.Max, ctx.CurrentTime) * SiblingScale;
        _siblingHealth = SiblingMaxHealth;
        _siblingEnd = ctx.CurrentTime + SimTime.FromSeconds(seconds);
    }

    private bool _tookHit;

    private void TakeHit(IncomingHit hit, SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        _tookHit = false;
        if (!ReferenceEquals(ctx, _bound) || !SiblingActive(now)) return;
        _tookHit = true;
        double taken = Math.Min(_siblingHealth, hit.Amount * Constants.IncomingDamageMultiplier);
        _siblingHealth -= taken;
        SiblingHit?.Invoke(ctx, taken);
        if (_siblingHealth > 0) return;
        Owner.Auras.Remove(Buff, now);
        SiblingDestroyed?.Invoke(ctx);
    }

    public void Reset()
    {
        _siblingHealth = 0;
        _siblingEnd = SimTime.Zero;
        _tookHit = false;
    }
}
