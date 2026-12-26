namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class FlashRevision : AeonaAbility
{
    public Func<SimTime, bool> Quickened { get; set; } = _ => false;

    public event Action<SimulationContext>? QuickenedCast;

    public FlashRevision(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
        ManaCostMultipliers.Add(now => Quickened(now) ? 0.0 : 1.0);
    }

    public override SimTime GetAdjustedCastTime(SimTime now = default) => Quickened(now) ? SimTime.Zero : base.GetAdjustedCastTime(now);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var quickened = Quickened(ctx.CurrentTime);
        PayCosts(ctx);
        if (quickened) QuickenedCast?.Invoke(ctx);
        var member = CastTargetMember(ctx);
        var done = Heal(ctx, member, Tuned.IntellectCoefficient);
        if (!quickened) Aeona.DeferredFate.Add(ctx, member, done.Raw * Tuned.HealToStaggerMultiplier);
        GainChrona(ctx, done.IsCrit, Tuned.ResourceGain, Tuned.ResourceGainCrit);
    }
}
