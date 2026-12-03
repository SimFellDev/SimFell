namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class OwedInBlood : GundeAbility
{
    public const int BuffEffectId = 3245;
    public const double BuffSeconds = 90.0;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, BuffSeconds, Constants.MaxStacks);

    public event Action<SimulationContext, EnemyTarget, int>? Spent;

    private (int Stacks, double Saved, SimTime At) _removed;

    private double _saved;

    public OwedInBlood(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        owner.Auras.OnGained += (aura, before, now) =>
        {
            if (aura.Def != Buff) return;
            double strength = owner.PrimaryAttribute(now);
            _saved = SavedAfterPickup(_saved, Math.Max(0, aura.Stacks - before), strength);
        };
        owner.Auras.OnRemoved += (aura, now) =>
        {
            if (aura.Def != Buff) return;
            _removed = (aura.Stacks, _saved, now);
            _saved = 0.0;
        };
    }

    public static double SavedAfterPickup(double saved, int stacks, double strength) =>
        Math.Min(Constants.MaxStacks * strength, saved + stacks * strength);

    private double Saved(SimTime now) =>
        Gunde.Auras.GetStacks(Buff, now) > 0 ? _saved : _removed.At == now ? _removed.Saved : 0.0;

    private int Stacks(SimTime now)
    {
        int held = Gunde.Auras.GetStacks(Buff, now);
        return held > 0 ? held : _removed.At == now ? _removed.Stacks : 0;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (Stacks(ctx.CurrentTime) == 0)
        {
            reason = explain ? $"{Name} needs a stack of Owed in Blood" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        int stacks = Stacks(now);
        double saved = Saved(now);
        Gunde.Auras.Remove(Buff, now);
        _removed = default;
        if (stacks == 0 || target is not { IsSleeping: false }) return;
        Gunde.Rend.Apply(ctx, target, saved);
        Spent?.Invoke(ctx, target, stacks);
    }
}
