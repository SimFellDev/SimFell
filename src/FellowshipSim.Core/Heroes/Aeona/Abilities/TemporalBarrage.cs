namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class TemporalBarrage : AeonaAbility
{
    public event Action<SimulationContext>? Bolted;

    public Func<SimTime, double> PrimaryMultiplier { get; set; } = _ => 1.0;

    public Func<SimTime, int> CleaveTargets { get; set; } = _ => 0;

    public double CleaveMultiplier { get; set; }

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

    public event Action<SimulationContext, PartyMember>? HealedBolt;

    private PartyMember? HealedMember(SimulationContext ctx)
    {
        if (Owner.FollowsLog && ctx.Outcomes.SelectMembers(Id, ctx.Party, 1, ctx) is [var logged, ..]) return logged;
        return Owner.CastMember ?? PartyTargets.LeastHealth(ctx);
    }
}
