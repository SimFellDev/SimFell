namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1061: "Beckon two Pink Flutterflies to dance around target ally. After 2 seconds, the target is instantly healed
/// for (355.6% of Intellect) plus an additional (91% of Intellect) every 1.5 seconds for 15 seconds. All healing done by
/// Fluttercall: Restore Life counts as Flutterfly Healing." 61 Mana. The wait is effect 1450 "Restore Life - Pollinating"
/// (hasted, <c>ChargeUpDuration</c> 2); the direct heal (effect 1449, <c>HeroMagicalDirect</c>) logs as 1061, and the heal
/// over time is effect 1448 (<c>HeroMagicalOT</c>), logged as 1001448.
/// </summary>
public partial class FluttercallRestoreLife : SylvieAbility
{
    public const int PollinatingEffectId = 1450;
    public const int HotEffectId = 1448;

    /// <summary>The ability text: "Beckon two Pink Flutterflies" (<see cref="FluttercallHeal.Beckon"/>).</summary>
    public const int PinkFlutterfliesBeckoned = 2;

    public static readonly AuraDef Pollinating = AuraDef.Effect("Fluttercall: Restore Life - Pollinating", PollinatingEffectId, Constants.ChargeUpDuration);
    /// <summary>Effect 1448's duration, 15 s (talent 172's <c>Mosse.PinkButterfly.Double.Hot.Duration</c>).</summary>
    public const double HotSecondsBase = Talents.TrailingRestoration.Constants.PinkButterflyDoubleHotDuration;

    public static readonly AuraDef Hot = AuraDef.Effect(AbilityName, HotEffectId, HotSecondsBase);

    /// <summary>The heal over time's seconds (Trailing Restoration adds 9).</summary>
    public double HotSeconds { get; set; } = HotSecondsBase;

    /// <summary>Crit chance added to the direct heal (Verdant Restoration).</summary>
    public double DirectCritChance { get; set; }

    /// <summary>Factors of the heal over time's ticks on a member (Saving Grace).</summary>
    public List<Func<PartyMember, SimTime, double>> HotMultipliers { get; } = new();

    private readonly Dictionary<PartyMember, PeriodicEffect> _hots = new();

    public FluttercallRestoreLife(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    /// <summary>True while <paramref name="member"/> has this heal over time (Shimmering Wings).</summary>
    public bool HasHot(PartyMember member) => _hots.TryGetValue(member, out var hot) && hot.IsActive;

    /// <summary>True while two Pink Flutterflies dance around <paramref name="member"/>: the wait and the heal over time (Symbiosis).</summary>
    public bool HasPinkFlutterflies(PartyMember member, SimTime now) => HasHot(member) || member.Actor.Auras.HasAura(Pollinating, now);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        var member = CastTargetMember(ctx);
        double wait = Constants.ChargeUpDuration / (1.0 + Owner.GetHaste(ctx.CurrentTime));
        Sylvie.FluttercallHeal.Beckon(ctx, PinkFlutterfliesBeckoned, wait);
        member.Actor.Auras.Apply(Pollinating.WithDuration(wait), ctx.CurrentTime);
        ctx.Schedule(SimTime.FromSeconds(wait), c => Land(c, member), AbilityName);
    }

    private void Land(SimulationContext ctx, PartyMember member)
    {
        double crit = CritChanceBonus;
        CritChanceBonus += DirectCritChance;
        FlutterflyHeal(ctx, member, Constants.FlashHealIntellectCoefficient, periodic: false, Id);
        CritChanceBonus = crit;

        if (_hots.TryGetValue(member, out var old) && old.IsActive) old.Stop(ctx);
        _hots[member] = PeriodicEffect.BeginHasted(ctx, Owner, AbilityName, HotSeconds, Constants.HotTickPeriod, tickOnStart: false,
            partialFinalTick: true, onTick: (c, fraction) =>
            {
                double factor = fraction;
                for (int i = 0; i < HotMultipliers.Count; i++) factor *= HotMultipliers[i](member, c.CurrentTime);
                FlutterflyHeal(c, member, Constants.HotIntellectCoefficientPerTick * factor, periodic: true, LogIds.Effect(HotEffectId));
            });
        member.Actor.Auras.Apply(Hot.WithDuration(HotSeconds), ctx.CurrentTime);
    }

    internal void ResetState() => _hots.Clear();
}
