namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1927: "Borrow time to mend a single ally, healing them for (1454% of Intellect). Stagger is applied to the target
/// for 30% of the healing as temporal debt ripples through their being. Generates 5 Chrona." Cast 1.5 s (hasted), 67 Mana; the
/// heal is effect 2688 (preset HeroMagicalDirect) under the ability's ID, and <c>Constants.HealToStaggerMultiplier</c> of it
/// goes into the member's Stagger. Chrona: tuning <c>ResourceGain</c> 6, <c>ResourceGainCrit</c> 9 (the text's 5 aside).
/// With Quickening the cast is free, instant and adds no Stagger.
/// </summary>
public partial class FlashRevision : AeonaAbility
{
    /// <summary>True while the next cast is Quickening's (free, instant, no Stagger).</summary>
    public Func<SimTime, bool> Quickened { get; set; } = _ => false;

    /// <summary>Raised as a Quickened cast resolves (Quickening spends a stack).</summary>
    public event Action<SimulationContext>? QuickenedCast;

    public FlashRevision(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
        ManaCostMultipliers.Add(now => Quickened(now) ? 0.0 : 1.0);
    }

    public override SimTime GetAdjustedCastTime(SimTime now = default) => Quickened(now) ? SimTime.Zero : base.GetAdjustedCastTime(now);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        bool quickened = Quickened(ctx.CurrentTime);
        PayCosts(ctx);
        if (quickened) QuickenedCast?.Invoke(ctx);
        var member = CastTargetMember(ctx);
        var done = Heal(ctx, member, Constants.IntellectCoefficient);
        if (!quickened) Aeona.DeferredFate.Add(ctx, member, done.Raw * Constants.HealToStaggerMultiplier);
        GainChrona(ctx, done.IsCrit, Constants.ResourceGain, Constants.ResourceGainCrit);
    }
}
