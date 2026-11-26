namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1072: "A Life Petal sprouts up near you, healing one ally for (589.9% of Intellect) every 2 seconds for 14
/// seconds, preferring the ally with the lowest health. Life Petal's healing wanes over time, healing for less the longer it
/// has been active. Life Petal gains Cooldown Acceleration equal to your Haste. Life Petal spawns 2 Boomshrooms when it
/// withers." 2 charges of 60 s, 79 Mana. Each tick is effect 1472 (<c>HeroMagicalDirect</c>), logged as 1072.
/// Game data (<c>BP_Mosse_HealingAoeTotem_TotemAoeActor</c>, game-data-authority): a tick heals
/// Lerp(1, <c>LowestPossibleHealScale</c>, clamp(elapsed / <c>LifeTime</c>, 0.01, 1)) of the full heal
/// (<c>Get Heal Scale Based On Elapsed Time</c> 187 to 407); ticks come every 2 s / Haste (529 to 781) over 14 + 0.5 / Haste
/// seconds (3617 to 3858), so 7 ticks at no Haste; each tick picks its ally again (<c>RemainingHealthActorSet</c>, 3058),
/// here the living member with the least health share (<see cref="PartyTargets.LeastHealth"/>), and in a replay the log's.
/// <c>BurstHealReduceExponentialPerTick</c> 0.85 is read by no node.
/// </summary>
public partial class LifePetal : SylvieAbility
{
    /// <summary>Boomshrooms a withered Life Petal leaves (the ability text).</summary>
    public const int Boomshrooms = 2;

    /// <summary>Seconds a petal lives past its <c>LifeTime</c>, divided by Haste (lifespan graph 3617 to 3858).</summary>
    public const double LifespanPadSeconds = 0.5;

    /// <summary>The least elapsed share the wane reads (the graph's clamp).</summary>
    public const double LeastElapsedShare = 0.01;

    private readonly List<SimTime> _sprouted = new();

    /// <summary>Raised as a Life Petal withers (Nurtured Haven).</summary>
    public event Action<SimulationContext>? Withered;

    public LifePetal(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown, AbilityCharges);
        ChargesRechargeWithHaste = true;
    }

    /// <summary>The Life Petals alive now.</summary>
    public int Alive => _sprouted.Count;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        Sprout(ctx);
    }

    /// <summary>A Life Petal sprouting now, with no cost or cooldown (Dryad's Haven's at a Safe Haven's end).</summary>
    public void Sprout(SimulationContext ctx)
    {
        var sprouted = ctx.CurrentTime;
        _sprouted.Add(sprouted);
        double haste = 1.0 + Owner.GetHaste(sprouted);
        double lifespan = Constants.LifeTime + LifespanPadSeconds / haste;
        PeriodicEffect.BeginHasted(ctx, Owner, Name, lifespan, Constants.HealHealPeriod, tickOnStart: false,
            partialFinalTick: false, onTick: (c, _) => Tick(c, sprouted, 1.0),
            onEnd: (c, _) => Wither(c, sprouted));
    }

    /// <summary>
    /// An extra tick of each Life Petal alive at <paramref name="power"/> of a tick, at the petal's wane now (Nettle to the
    /// Petal 1, Symbiosis 0.25; game data: they read the time scale and move nothing).
    /// </summary>
    public void ExtraTick(SimulationContext ctx, double power)
    {
        for (int i = 0; i < _sprouted.Count; i++) Tick(ctx, _sprouted[i], power);
    }

    /// <summary>The share of a full heal a petal heals <paramref name="elapsedSeconds"/> after it sprouted.</summary>
    public static double Wane(double elapsedSeconds)
    {
        double t = Math.Clamp(elapsedSeconds / Constants.LifeTime, LeastElapsedShare, 1.0);
        return 1.0 + (Constants.LowestPossibleHealScale - 1.0) * t;
    }

    private void Tick(SimulationContext ctx, SimTime sprouted, double power)
    {
        var member = HealedMember(ctx);
        if (member != null) Heal(ctx, member, Constants.HealIntellectCoefficient * Wane((ctx.CurrentTime - sprouted).TotalSeconds) * power);
    }

    private PartyMember? HealedMember(SimulationContext ctx)
    {
        if (Owner.FollowsLog && ctx.Outcomes.SelectMembers(HealLogId, ctx.Party, 1, ctx) is [var logged, ..]) return logged;
        return PartyTargets.LeastHealth(ctx);
    }

    private void Wither(SimulationContext ctx, SimTime sprouted)
    {
        _sprouted.Remove(sprouted);
        Sylvie.Shroomsplosion.Bud(ctx, Boomshrooms);
        Withered?.Invoke(ctx);
    }

    internal void ResetState() => _sprouted.Clear();
}
