namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

/// <summary>
/// Ability 1106, a Kick Technique finisher (Wind Kick then Earth Fist): "Perform a roundhouse kick, dealing 232.05% of
/// Agility damage to your target and nearby enemies. Lashing Stormkick heals you for 50% of the damage it deals. AFFECTED
/// BY STORMFALL: Lashing Stormkick deals +100% increased damage when it can consume a stack of Stormfall. Can be used
/// during Global Cooldown". Logged under 1106. Its damage falls off beyond <see cref="Constants.TargetThresholdForDamageScale"/>
/// enemies (game data targetCountFalloff of effect 1537).
/// </summary>
public partial class LashingStormkick : MeikoFinisher
{
    /// <summary>"+100% increased damage when it can consume a stack of Stormfall."</summary>
    public const double StormfallMultiplier = 2.0;

    /// <summary>
    /// "Lashing Stormkick heals you for 50% of the damage it deals": one heal of 0.5 × the damage of each kick over every
    /// enemy it struck, Perfect Storm's extra kick too, logged under 1106 with no crit. Combat logs: 97 heals in
    /// 7Zmfx9gq6HjvThzc fight 2 and 106 in GXFz3pZ94aQr2chV fight 3 at a median of 0.5000 of the kick's damage at their
    /// timestamp, and 50 more in GXFz3pZ94aQr2chV fight 3 at 0.5000 of Perfect Storm's kick (2310).
    /// </summary>
    public const double HealDamageShare = 0.5;

    /// <summary>
    /// The seconds a heal of a kick whose hits land after the kick (a replay's, at their log times) waits for the kick's other
    /// hits. A kick's hits straddle up to 3 ms, and its log heal is at the last of them: over the Meiko slices of patch 0.5.1.0,
    /// 3,715 of the 3,767 heals are half the kick hits of the 4 ms up to the heal within 1%
    /// (<c>LashingStormkickHealLogTests</c>). On patch 0.5.0.0, 2,568 of 2,992 were half those of the 34 ms up to it.
    /// </summary>
    public const double ReplayHealGatherSeconds = 0.004;

    /// <summary>The cast's kick struck, with its damage multiplier (Perfect Storm).</summary>
    public event Action<SimulationContext, EnemyTarget, double>? Kicked;

    /// <summary>
    /// A kick's hits landed, its own or Perfect Storm's: the enemies they struck and whether the cast consumed Stormfall
    /// (Whipping Apex). In a replay the hits land at their log times, after <see cref="Kicked"/>.
    /// </summary>
    public event Action<SimulationContext, int, bool>? KickLanded;

    public LashingStormkick(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory, Technique.Kick, Technique.Fist)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.AgilityCoefficient;
        AoeTargetThreshold = Constants.TargetThresholdForDamageScale;
        // The heal sums the hits of a kick, its own and Perfect Storm's, as they land (in a replay at the log's hit times).
        owner.OnDamageDealtBy(DamageLogId, Landed);
        owner.OnDamageDealtBy(Talents.PerfectStorm.DamageId, Landed);
    }

    // The damage and the count of the hits landed since the last heal (Whipping Apex counts the enemies a kick struck), and
    // whether the last cast consumed Stormfall.
    private double _toHeal;
    private int _landed;
    private bool _stormfall;
    private bool _healDue;

    private bool _kicking;

    // A hit of a kick: in a sim it lands inside Kick, which heals after it; a hit landing later (a replay's, at its log time)
    // heals once at its time with the kick's other hits of that time.
    private void Landed(in DamageContext hit)
    {
        _toHeal += hit.Amount;
        _landed++;
        if (_kicking || _healDue || hit.SimContext is not { } ctx) return;
        // ReplayHealGatherSeconds after the hit: the kick's other hits land first, so one heal has them all.
        GatherHeal(ctx);
    }

    private void HealDealt(SimulationContext ctx)
    {
        double amount = HealDamageShare * _toHeal;
        int landed = _landed;
        _toHeal = 0;
        _landed = 0;
        if (amount > 0) HealAmount(ctx, ctx.HeroMember, amount);
        if (landed > 0) KickLanded?.Invoke(ctx, landed, _stormfall);
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        bool stormfall = Meiko.ConsumeCharge(RisingStorm.Stormfall, ctx);
        // Perfect Storm's kick, 0.4 s later, is of the same cast.
        _stormfall = stormfall;
        double multiplier = stormfall ? StormfallMultiplier : 1.0;
        Kick(ctx, target, multiplier);
        Kicked?.Invoke(ctx, target, multiplier);
    }

    /// <summary>
    /// One kick on <paramref name="target"/> and the enemies near it, under <paramref name="damageId"/> (the ability's own
    /// ID by default).
    /// </summary>
    public void Kick(SimulationContext ctx, EnemyTarget target, double damageMultiplier, int? damageId = null, string? name = null)
    {
        _kicking = true;
        DealAoeDamage(ctx, ctx.ActiveEnemies.Count == 0 ? [target] : ctx.ActiveEnemies, damageMultiplier, overrideId: damageId, overrideName: name);
        _kicking = false;
        if (_healDue) return;
        // A replay lands the kick's hits at their log times, which straddle up to 3 ms: the hits landed inside the kick are
        // its first, and its heal waits for the rest as a later hit's heal does.
        if (Meiko.FollowsLog && _landed > 0) GatherHeal(ctx);
        else if (!Meiko.FollowsLog) HealDealt(ctx);
    }

    private void GatherHeal(SimulationContext ctx)
    {
        _healDue = true;
        ctx.Schedule(SimTime.FromSeconds(ReplayHealGatherSeconds), c =>
        {
            _healDue = false;
            HealDealt(c);
        }, AbilityName);
    }

    /// <summary>A new fight starts with no heal due.</summary>
    public void Reset()
    {
        _toHeal = 0;
        _landed = 0;
        _stormfall = false;
        _healDue = false;
    }
}
