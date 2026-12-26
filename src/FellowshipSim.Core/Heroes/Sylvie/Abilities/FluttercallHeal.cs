namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class FluttercallHeal : SylvieAbility
{
    public const int HealEffectId = 1445;

    public static readonly double AssignedSeconds = 1_000_000;

    private readonly record struct AssignedFlutterfly(PartyMember Member, PeriodicEffect Ticks, SimTime Since);

    public static readonly AuraDef Assigned = AuraDef.Effect(AbilityName, HealEffectId);

    private readonly List<AssignedFlutterfly> _assigned = new();

    public bool Overcharged { get; set; }

    public int OverchargedTargets { get; set; }

    public FastStart? FastStart { get; set; }

    public List<Func<PartyMember, SimTime, double>> HealMultipliers { get; } = new();

    public FluttercallHeal(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
        HealLogId = LogIds.Effect(HealEffectId);
    }

    public override double ManaCostNow(SimTime now) =>
        base.ManaCostNow(now) * (Overcharged ? SynchronizedFlutteringManaMultiplier : 1.0);

    public double SynchronizedFlutteringManaMultiplier { get; set; } = 1.0;

    public int AssignedCount => _assigned.Count;

    public bool HasFlutterfly(PartyMember member)
    {
        foreach (var flutterfly in _assigned) if (ReferenceEquals(flutterfly.Member, member)) return true;
        return false;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        if (Overcharged)
        {
            var party = ctx.Party;
            var sent = 0;
            var most = Math.Min(OverchargedTargets, Sylvie.PinkFlutterflies);
            for (var i = 0; i < party.Count && sent < most; i++)
            {
                if (party[i].Health.IsDead) continue;
                Assign(ctx, party[i]);
                sent++;
            }
        }
        else Assign(ctx, CastTargetMember(ctx));
    }

    public void Assign(SimulationContext ctx, PartyMember member)
    {
        if (Sylvie.PinkFlutterflies <= 0) return;
        var index = _assigned.FindIndex(a => ReferenceEquals(a.Member, member));
        if (index < 0 && _assigned.Count >= Sylvie.PinkFlutterflies) index = HighestHealthShare();
        if (index >= 0) CallAway(ctx, index);

        var fast = FastStart;
        var ticks = PeriodicEffect.BeginHasted(ctx, Owner, Name, AssignedSeconds, fast?.Period ?? BasePeriod, tickOnStart: false,
            partialFinalTick: false, onTick: (c, _) => Tick(c, member));
        if (fast is { } fastStart) ctx.Schedule(SimTime.FromSeconds(fastStart.Seconds), _ => { if (ticks.IsActive) ticks.ChangePeriod(BasePeriod); }, "Flutterswift ends");
        _assigned.Add(new(member, ticks, ctx.CurrentTime));
        member.Actor.Auras.Apply(Assigned, ctx.CurrentTime);
    }

    public void Beckon(SimulationContext ctx, int count, double heldSeconds)
    {
        var now = ctx.CurrentTime;
        _beckoned.RemoveAll(t => t <= now);
        var idle = Math.Max(0, Sylvie.PinkFlutterflies - _assigned.Count - _beckoned.Count);
        if (idle + _assigned.Count < count) return;
        for (var i = idle; i < count; i++) CallAway(ctx, HighestHealthShare());
        for (var i = 0; i < count; i++) _beckoned.Add(now + SimTime.FromSeconds(heldSeconds));
    }

    private readonly List<SimTime> _beckoned = new();

    private int HighestHealthShare()
    {
        var index = 0;
        for (var i = 1; i < _assigned.Count; i++)
            if (_assigned[i].Member.Health.Share > _assigned[index].Member.Health.Share) index = i;
        return index;
    }

    private void CallAway(SimulationContext ctx, int index)
    {
        var (member, ticks, _) = _assigned[index];
        _assigned.RemoveAt(index);
        ticks.Stop(ctx);
        member.Actor.Auras.Remove(Assigned, ctx.CurrentTime);
    }

    private double BasePeriod => Tuned.HotTickPeriod;

    private void Tick(SimulationContext ctx, PartyMember member)
    {
        var factor = 1.0;
        for (var i = 0; i < HealMultipliers.Count; i++) factor *= HealMultipliers[i](member, ctx.CurrentTime);
        FlutterflyHeal(ctx, member, Tuned.HotIntellectCoefficientPerTick * factor, periodic: true, HealLogId);
    }

    internal void ResetState()
    {
        _assigned.Clear();
        _beckoned.Clear();
    }
}
