namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1926: "Launch a series of bolts of temporal energy at a single target ... Each bolt of Temporal Barrage deals
/// (191% of Intellect) magic damage to an enemy or (522% of Intellect) healing to an ally. Can move while channeling.
/// DEFERRED FATE: RELAY ... Generates 4 Chrona per bolt. Critical Strike chance to generate 6 Chrona." A 2 s channel ticking
/// every 0.5 s (hasted), a bolt at each tick; 15 s cooldown shortened by Haste as it starts (game data
/// <c>cooldownDurationScalesOff</c> has Haste); 49 Mana. An action list casts it on an enemy; a cast on a member
/// (<see cref="Hero.CastMember"/>) or with no enemy heals (the log's member in a replay, the cast's member or the member with
/// the least health share in a sim). A bolt leaves at the channel's start and
/// at each of its 4 ticks.
/// </summary>
public partial class TemporalBarrage : AeonaAbility
{
    /// <summary>Raised at each bolt (Temporal Shift).</summary>
    public event Action<SimulationContext>? Bolted;

    /// <summary>The multiplier of a bolt on the cast's target now (Paradoxical Twist: 1.8 during Fleeting Hour).</summary>
    public Func<SimTime, double> PrimaryMultiplier { get; set; } = _ => 1.0;

    /// <summary>The enemies near the target a bolt also strikes now, at <see cref="CleaveMultiplier"/> (Paradoxical Twist).</summary>
    public Func<SimTime, int> CleaveTargets { get; set; } = _ => 0;

    /// <summary>The share of a bolt's damage on each enemy near the target (Paradoxical Twist: 0.5).</summary>
    public double CleaveMultiplier { get; set; }

    /// <summary>Chrona each enemy struck near the target adds (Paradoxical Twist: 1).</summary>
    public double CleaveChrona { get; set; }

    public TemporalBarrage(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.DamageIntellectCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        SetChannel(AbilityChannelTime, AbilityChannelTick);
        ManaCost = AbilityCost;
        HealsAnAlly = true;
        Dealt += (ctx, target, dealt, crit) =>
        {
            Aeona.Relay(ctx, this, dealt);
            if (target == _boltTarget) GainChrona(ctx, crit, Constants.ResourceGain, Constants.ResourceGainCrit, target);
            else Aeona.GainChrona(ctx, CleaveChrona, target);
        };
    }

    private EnemyTarget? _boltTarget;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
        // The channel's first bolt leaves at its start: 5 bolts a cast, the first 0.43 to 0.70 s after the cast and the rest
        // a hasted 0.5 s apart (3ZFzwxmn4JaYqR12 fight 1 @ 31.034, 48.267, 58.617, 67.538).
        OnChannelTick(ctx, target, 1.0);
    }

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        var now = ctx.CurrentTime;
        Bolted?.Invoke(ctx);
        if (Owner.CastMember == null && target is { IsSleeping: false })
        {
            _boltTarget = target;
            DealReported(ctx, target, fraction * PrimaryMultiplier(now));
            int cleave = CleaveTargets(now);
            if (cleave > 0)
            {
                int struck = 0;
                foreach (var enemy in ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemiesExcept(target), ctx))
                {
                    if (enemy == target) continue;
                    if (struck++ >= cleave) break;
                    DealReported(ctx, enemy, fraction * CleaveMultiplier);
                }
            }
            return;
        }
        var member = HealedMember(ctx);
        if (member == null) return;
        var done = Heal(ctx, member, Constants.HealIntellectCoefficient * fraction);
        GainChrona(ctx, done.IsCrit, Constants.ResourceGain, Constants.ResourceGainCrit);
        HealedBolt?.Invoke(ctx, member);
    }

    /// <summary>Raised as a bolt heals a member (Paradoxical Twist's cleanse).</summary>
    public event Action<SimulationContext, PartyMember>? HealedBolt;

    private PartyMember? HealedMember(SimulationContext ctx)
    {
        if (Owner.FollowsLog && ctx.Outcomes.SelectMembers(Id, ctx.Party, 1, ctx) is [var logged, ..]) return logged;
        return Owner.CastMember ?? PartyTargets.LeastHealth(ctx);
    }
}
