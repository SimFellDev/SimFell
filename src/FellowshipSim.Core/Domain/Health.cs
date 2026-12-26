namespace FellowshipSim.Core.Domain;

public sealed class Health
{
    private readonly PartyMember _member;

    internal Health(PartyMember member) => _member = member;

    public double Max
    {
        get
        {
            var actor = _member.Actor;
            return actor.Auras.Fold(StatType.MaxHealth, actor.Stats.MaxHealthWithStamina(actor.Stats.StaminaFactor(actor.Auras.FoldOf(StatType.Stamina))));
        }
    }

    public double Current { get; private set; }

    public double Share => Max > 0 ? Math.Clamp(Current / Max, 0.0, 1.0) : 0.0;

    public bool IsDead { get; private set; }

    public double Lose(double amount, SimulationContext ctx, DeathCause? cause = null)
    {
        if (IsDead || amount <= 0) return 0.0;
        var before = Current;
        if (Current - amount > 0)
        {
            Current -= amount;
            _member.RaiseHealthChanged(before, ctx);
            return amount;
        }
        var kept = ctx.Deaths && _member.KeptFromDeath(ctx);
        if (!kept && ctx.DeathPrevention is { } prevention && prevention.Covers(_member))
        {
            Current = DeathPrevention.LandingHealth(_member, ctx);
            prevention.Rescue(_member, Current - (before - amount), cause, ctx);
            if (Current != before) _member.RaiseHealthChanged(before, ctx);
            return before;
        }
        if (kept || !ctx.Deaths)
        {
            Current = Math.Min(Current, 1.0);
            if (Current < before) _member.RaiseHealthChanged(before, ctx);
            return before - Current;
        }
        Current = 0;
        IsDead = true;
        _member.Die(ctx);
        return before;
    }

    public double Restore(double amount, SimulationContext ctx)
    {
        if (IsDead || amount <= 0) return 0.0;
        var before = Current;
        Current = Math.Min(Max, Current + amount);
        if (Current > before) _member.RaiseHealthChanged(before, ctx);
        return Current - before;
    }

    public void Set(double value, SimulationContext ctx)
    {
        if (IsDead) return;
        var before = Current;
        Current = Math.Clamp(value, 1.0, Math.Max(1.0, Max));
        if (Current != before) _member.RaiseHealthChanged(before, ctx);
    }

    internal void Fill()
    {
        Current = Max;
        IsDead = false;
        _member.ClearAbsorbs();
    }

    internal void Kill(SimulationContext ctx)
    {
        if (IsDead) return;
        Current = 0;
        IsDead = true;
        _member.Die(ctx);
    }

    internal void Revive(double share)
    {
        Current = Math.Max(1.0, Math.Clamp(share, 0.0, 1.0) * Max);
        IsDead = false;
    }
}
