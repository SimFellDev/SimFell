namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class OwedInBlood : GundeAbility
{
    public const int BuffEffectId = 3245;
    public const double BuffSeconds = 90.0;

    private readonly record struct RemovedStacks(int Stacks, double Saved, SimTime At);

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId,
        t.Of<Tuning>().BuffSeconds, t.Of<Tuning>().MaxStacks));

    public AuraDef Held { get; private set; }

    public double StackShareLostOnDeath { get; set; }

    public event Action<SimulationContext, EnemyTarget, int>? Spent;

    private RemovedStacks _removed;

    private double _saved;

    public OwedInBlood(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        Held = Tunings.Aura(Buff);
        StackShareLostOnDeath = Tunings.Of<Tuning>().PercentageOfStacksToRemoveOnDeath;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        owner.Auras.OnGained += (aura, before, now) =>
        {
            if (aura.Id != Buff.Id) return;
            var strength = owner.PrimaryAttribute(now);
            _saved = SavedAfterPickup(before == 0 ? 0.0 : _saved, Math.Max(0, aura.Stacks - before), strength, Held.MaxStacks);
        };
        owner.Auras.OnRemoved += (aura, now) =>
        {
            if (aura.Id != Buff.Id) return;
            _removed = new(aura.Stacks, _saved, now);
            _saved = 0.0;
        };
    }

    public static double SavedAfterPickup(double saved, int stacks, double strength, int maxStacks) =>
        Math.Min(maxStacks * strength, saved + stacks * strength);

    public void RaiseMaxStacks(int maxStacks)
    {
        Gunde.SituationalAuras.Remove(Held);
        Held = Tunings.Aura(Buff).WithMaxStacks(maxStacks);
        Gunde.SituationalAuras.Add(Held);
    }

    internal void LoseStacksOnDeath(SimTime now)
    {
        var lost = (int)Math.Round(Gunde.Auras.GetStacks(Buff, now) * StackShareLostOnDeath, MidpointRounding.AwayFromZero);
        if (lost > 0) Gunde.Auras.ConsumeStack(Buff, now, lost);
    }

    private double Saved(SimTime now) =>
        Gunde.Auras.GetStacks(Buff, now) > 0 ? _saved : _removed.At == now ? _removed.Saved : 0.0;

    private int Stacks(SimTime now)
    {
        var held = Gunde.Auras.GetStacks(Buff, now);
        return held > 0 ? held : _removed.At == now ? _removed.Stacks : 0;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Stacks(ctx.CurrentTime) == 0)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs a stack of Owed in Blood" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        var stacks = Stacks(now);
        var saved = Saved(now);
        Gunde.Auras.Remove(Buff, now);
        _removed = default;
        if (stacks == 0 || target is not { IsSleeping: false }) return;
        Gunde.Rend.Apply(ctx, target, saved);
        Spent?.Invoke(ctx, target, stacks);
    }
}
