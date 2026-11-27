namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1060: "Assign one of your Pink Flutterflies to an ally, healing them for (181.5% of Intellect) every 3 seconds
/// until it is called away. All healing done by Fluttercall: Heal counts as Flutterfly Healing." Cast 1.2 s (hasted), 39
/// Mana. Each tick is effect 1445 (<c>HeroMagicalOT</c>), logged as 1001445. Sylvie has
/// <see cref="Sylvie.PinkFlutterflies"/> Pink Flutterflies: a cast on an ally with none moves the one assigned longest ago.
/// With Synchronized Fluttering every cast is overcharged and sends one to each living ally (combat logs: each cast of the
/// talented players applies 1001445 to 4 players, 4,056 applications for 2,104 cast events in the 21 Sylvie slices).
/// </summary>
public partial class FluttercallHeal : SylvieAbility
{
    public const int HealEffectId = 1445;

    /// <summary>A Pink Flutterfly stays until called away: no game data duration, so a period longer than any fight.</summary>
    public const double AssignedSeconds = 1_000_000;

    public static readonly AuraDef Assigned = AuraDef.Effect(AbilityName, HealEffectId);

    private readonly List<(PartyMember Member, PeriodicEffect Ticks, SimTime Since)> _assigned = new();

    /// <summary>True when each cast sends a flutterfly to every living ally (Synchronized Fluttering).</summary>
    public bool Overcharged { get; set; }

    /// <summary>The tick period of a newly assigned flutterfly for its first seconds (Flutterswift); null for none.</summary>
    public (double Period, double Seconds)? FastStart { get; set; }

    /// <summary>Factors of this ability's heal on a member (Shimmering Wings).</summary>
    public List<Func<PartyMember, SimTime, double>> HealMultipliers { get; } = new();

    public FluttercallHeal(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
        HealLogId = LogIds.Effect(HealEffectId);
    }

    public override double ManaCostNow(SimTime now) =>
        base.ManaCostNow(now) * (Overcharged ? SynchronizedFlutteringManaMultiplier : 1.0);

    /// <summary>Talent 20's <c>CastedMulti.ManaMultiplier</c>: "The mana cost is increased by 100% when Overcharged".</summary>
    public double SynchronizedFlutteringManaMultiplier { get; set; } = 1.0;

    /// <summary>The members with a Pink Flutterfly now.</summary>
    public int AssignedCount => _assigned.Count;

    public bool HasFlutterfly(PartyMember member)
    {
        foreach (var a in _assigned) if (ReferenceEquals(a.Member, member)) return true;
        return false;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        if (Overcharged)
        {
            var party = ctx.Party;
            int sent = 0;
            for (int i = 0; i < party.Count && sent < Sylvie.PinkFlutterflies; i++)
            {
                if (party[i].Health.IsDead) continue;
                Assign(ctx, party[i]);
                sent++;
            }
        }
        else Assign(ctx, CastTargetMember(ctx));
    }

    /// <summary>
    /// A flutterfly begins healing <paramref name="member"/>: an idle one first, else the one on the member of the highest
    /// health share, the one on <paramref name="member"/> last (game data, <c>AcquirePinkButterflies</c> 1088 to 1189; a member
    /// takes one heal over time of it at a time, 7747).
    /// </summary>
    public void Assign(SimulationContext ctx, PartyMember member)
    {
        int index = _assigned.FindIndex(a => ReferenceEquals(a.Member, member));
        if (index < 0 && _assigned.Count >= Sylvie.PinkFlutterflies) index = HighestHealthShare();
        if (index >= 0) CallAway(ctx, index);

        var fast = FastStart;
        var ticks = PeriodicEffect.BeginHasted(ctx, Owner, Name, AssignedSeconds, fast?.Period ?? BasePeriod, tickOnStart: false,
            partialFinalTick: false, onTick: (c, _) => Tick(c, member));
        if (fast is { } f) ctx.Schedule(SimTime.FromSeconds(f.Seconds), _ => { if (ticks.IsActive) ticks.ChangePeriod(BasePeriod); }, "Flutterswift ends");
        _assigned.Add((member, ticks, ctx.CurrentTime));
        member.Actor.Auras.Apply(Assigned, ctx.CurrentTime);
    }

    /// <summary>
    /// <paramref name="count"/> Pink Flutterflies Fluttercall: Restore Life beckons: idle ones first, then the ones healing the
    /// members of the highest health share. Those stop healing. The beckoned ones are busy for <paramref name="heldSeconds"/>,
    /// the ability's wait, and idle after it. With fewer free than <paramref name="count"/> it takes none. Game data
    /// (game-data-authority): <c>GA_Mosse_PinkButterfly_Double</c> 188 takes 2 through <c>AcquirePinkButterflies</c>, which
    /// ranks an idle one first and then the holder of the least missing health share (1189 to 1968), and takes none with too
    /// few (303, 1405); the Pollinating effect has them Occupied, and its end puts them back idle on Sylvie. Combat logs: a
    /// Restore Life cast removes 1001445 from two members at the cast, or from none while two are idle (xkGbdm8aNDwTcgjF
    /// fight 17: 27 of 46 casts remove two, 19 none; p8VJDcBdxa7ghqG3 fight 124: 37 of 63 remove two, 1 one, 25 none).
    /// No 1001445 comes back with no Fluttercall: Heal cast.
    /// </summary>
    public void Beckon(SimulationContext ctx, int count, double heldSeconds)
    {
        var now = ctx.CurrentTime;
        _beckoned.RemoveAll(t => t <= now);
        int idle = Math.Max(0, Sylvie.PinkFlutterflies - _assigned.Count - _beckoned.Count);
        if (idle + _assigned.Count < count) return;
        for (int i = idle; i < count; i++) CallAway(ctx, HighestHealthShare());
        for (int i = 0; i < count; i++) _beckoned.Add(now + SimTime.FromSeconds(heldSeconds));
    }

    // The ends of the waits of the Pink Flutterflies a Restore Life beckoned.
    private readonly List<SimTime> _beckoned = new();

    private int HighestHealthShare()
    {
        int index = 0;
        for (int i = 1; i < _assigned.Count; i++)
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

    /// <summary>The ability's <c>HotTickPeriod</c>: a tick each 3 s / Haste (effect 1445 has no <c>TickrateNotAffectedByHaste</c>).</summary>
    private const double BasePeriod = Constants.HotTickPeriod;

    private void Tick(SimulationContext ctx, PartyMember member)
    {
        double factor = 1.0;
        for (int i = 0; i < HealMultipliers.Count; i++) factor *= HealMultipliers[i](member, ctx.CurrentTime);
        FlutterflyHeal(ctx, member, Constants.HotIntellectCoefficientPerTick * factor, periodic: true, HealLogId);
    }

    internal void ResetState()
    {
        _assigned.Clear();
        _beckoned.Clear();
    }
}
