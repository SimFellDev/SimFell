namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class LifePetal : SylvieAbility
{
    public const int Boomshrooms = 2;

    public const double LifespanPadSeconds = 0.5;

    public const double LeastElapsedShare = 0.01;

    private readonly List<SimTime> _sprouted = new();

    public event Action<SimulationContext>? Withered;

    public LifePetal(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        SetCooldown(AbilityCooldown, AbilityCharges);
        ChargesRechargeWithHaste = true;
    }

    public int Alive => _sprouted.Count;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        Sprout(ctx);
    }

    public void Sprout(SimulationContext ctx)
    {
        var sprouted = ctx.CurrentTime;
        _sprouted.Add(sprouted);
        var haste = 1.0 + Owner.GetHaste(sprouted);
        var lifespan = Tuned.LifeTime + Tuned.LifespanPadSeconds / haste;
        PeriodicEffect.BeginHasted(ctx, Owner, Name, lifespan, Tuned.HealHealPeriod, tickOnStart: false,
            partialFinalTick: false, onTick: (c, _) => Tick(c, sprouted, 1.0),
            onEnd: (c, _) => Wither(c, sprouted));
    }

    public void ExtraTick(SimulationContext ctx, double power)
    {
        for (var i = 0; i < _sprouted.Count; i++) Tick(ctx, _sprouted[i], power);
    }

    public double Wane(double elapsedSeconds)
    {
        var elapsedShare = Tuned.LifeTime > 0 ? Math.Min(1.0, Math.Max(Tuned.LeastElapsedShare, elapsedSeconds / Tuned.LifeTime)) : 1.0;
        return 1.0 + (Tuned.LowestPossibleHealScale - 1.0) * elapsedShare;
    }

    private void Tick(SimulationContext ctx, SimTime sprouted, double power)
    {
        var member = HealedMember(ctx);
        if (member != null) Heal(ctx, member, Tuned.HealIntellectCoefficient * Wane((ctx.CurrentTime - sprouted).TotalSeconds) * power);
    }

    private PartyMember? HealedMember(SimulationContext ctx)
    {
        if (Owner.FollowsLog && ctx.Outcomes.SelectMembers(HealLogId, ctx.Party, 1, ctx) is [var logged, ..]) return logged;
        return PartyTargets.LeastHealth(ctx);
    }

    private void Wither(SimulationContext ctx, SimTime sprouted)
    {
        _sprouted.Remove(sprouted);
        Sylvie.Shroomsplosion.Bud(ctx, Tuned.Boomshrooms);
        Withered?.Invoke(ctx);
    }

    internal void ResetState() => _sprouted.Clear();
}
