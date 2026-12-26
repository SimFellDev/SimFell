namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class VoidbringersTouch : Ability
{
    public const int DebuffEffectId = 68;
    public const double CritChance = 1.0;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, DebuffEffectId, t.Of<Tuning>().AbilityDuration));

    private EnemyTarget? _target;
    private double _stored;
    private int _touch;
    private SimulationContext? _fight;

    public VoidbringersTouch(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().MaxDamageCoefficient;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        owner.OnDamageDealt += (in dmg) =>
        {
            if (_target == null || dmg.AbilityId == DamageLogId || dmg.SimContext is not { } ctx || ctx != _fight) return;
            _stored += Tuned.AccumulativeDamageFactor * dmg.Amount;
            if (_stored >= Cap(ctx) || (_target.MaxHealth > 0 && _stored >= _target.CurrentHealth)) Erupt(ctx);
        };
    }

    private double Cap(SimulationContext ctx) =>
        Tuned.MaxDamageCoefficient * Owner.PrimaryAttribute(ctx.CurrentTime);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (_fight != ctx)
        {
            _fight = ctx;
            _target = null;
            ctx.EnemyDemising += (c, enemy) => { if (enemy == _target) Erupt(c); };
        }
        if (_target != null) Erupt(ctx);
        _target = target;
        target.Auras.Apply(Debuff, ctx.CurrentTime);
        _stored = 0.0;
        var touch = ++_touch;
        ctx.Schedule(SimTime.FromSeconds(Tuned.AbilityDuration), c => { if (touch == _touch) Erupt(c); }, Name);
    }

    private void Erupt(SimulationContext ctx)
    {
        if (_target is not { } target) return;
        target.Auras.Remove(Debuff, ctx.CurrentTime);
        var cap = Cap(ctx);
        var share = cap > 0 ? Math.Min(1.0, _stored / cap) : 0.0;
        _target = null;
        _stored = 0.0;
        _touch++;
        if (share <= 0.0) return;
        DealDamage(ctx, target, damageMultiplier: share, extraCritChance: Tuned.CritChance);
    }
}
