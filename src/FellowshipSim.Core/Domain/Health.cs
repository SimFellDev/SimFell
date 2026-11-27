namespace FellowshipSim.Core.Domain;

/// <summary>
/// A party member's health. <see cref="Max"/> is its actor's <see cref="StatBlock.MaxHealth"/>. Health changes at events
/// alone, through <see cref="Lose"/> and <see cref="Restore"/>. A loss to 0 kills the member
/// (<see cref="PartyMember.BeforeDeath"/> can keep it at 1), unless the fight has no deaths
/// (<see cref="SimulationContext.Deaths"/>): then health stops at 1. In a tank's sim (<see cref="SimulationContext.ExternalHealing"/>)
/// such a loss of the hero is a death of the fight's count with no death of the member: its health is full again. A dead
/// member loses and restores nothing until <see cref="SimulationContext.Revive"/>.
/// </summary>
public sealed class Health
{
    private readonly PartyMember _member;

    internal Health(PartyMember member) => _member = member;

    /// <summary>
    /// The member's max health: its actor's <see cref="StatBlock.MaxHealth"/> with the Stamina modifiers of the actor's auras
    /// (<see cref="StatBlock.MaxHealthWithStamina"/>; the live gem power overcap, <see cref="Customization.Gems.Gem.ChangePower"/>),
    /// then with their <see cref="StatType.MaxHealth"/> modifiers.
    /// </summary>
    public double Max
    {
        get
        {
            var actor = _member.Actor;
            return actor.Auras.Fold(StatType.MaxHealth, actor.Stats.MaxHealthWithStamina(actor.Auras.Fold(StatType.Stamina, 1.0)));
        }
    }

    /// <summary>The member's health now.</summary>
    public double Current { get; private set; }

    /// <summary><see cref="Current"/> as a share of <see cref="Max"/>, from 0 to 1.</summary>
    public double Share => Max > 0 ? Math.Clamp(Current / Max, 0.0, 1.0) : 0.0;

    /// <summary>True from the member's death to its revive.</summary>
    public bool IsDead { get; private set; }

    /// <summary>
    /// The member loses <paramref name="amount"/> health; returns the health it lost. A loss to 0 kills it, unless a
    /// <see cref="PartyMember.BeforeDeath"/> handler keeps it at 1 or the fight has no deaths.
    /// </summary>
    public double Lose(double amount, SimulationContext ctx)
    {
        if (IsDead || amount <= 0) return 0.0;
        double before = Current;
        if (Current - amount > 0)
        {
            Current -= amount;
            _member.RaiseHealthChanged(before, ctx);
            return amount;
        }
        if (!ctx.Deaths || _member.KeptFromDeath(ctx))
        {
            Current = Math.Min(Current, 1.0);
            if (Current < before) _member.RaiseHealthChanged(before, ctx);
            return before - Current;
        }
        if (ctx.ExternalHealing is { } external && ReferenceEquals(external.Member, _member))
        {
            // A death of a tank's sim: full health again, and the fight goes on.
            Current = Max;
            external.Death(ctx);
            if (Current != before) _member.RaiseHealthChanged(before, ctx);
            return before;
        }
        Current = 0;
        IsDead = true;
        _member.Die(ctx);
        return before;
    }

    /// <summary>The member regains up to <paramref name="amount"/> health, to <see cref="Max"/>; returns the health it regained.</summary>
    public double Restore(double amount, SimulationContext ctx)
    {
        if (IsDead || amount <= 0) return 0.0;
        double before = Current;
        Current = Math.Min(Max, Current + amount);
        if (Current > before) _member.RaiseHealthChanged(before, ctx);
        return Current - before;
    }

    /// <summary>
    /// The living member's health is <paramref name="value"/>, from 1 to <see cref="Max"/>: a replay that follows a log's
    /// health. A change raises the hero's <see cref="Hero.OnHealthChanged"/> for the hero's member. A dead member keeps 0.
    /// </summary>
    public void Set(double value, SimulationContext ctx)
    {
        if (IsDead) return;
        double before = Current;
        Current = Math.Clamp(value, 1.0, Math.Max(1.0, Max));
        if (Current != before) _member.RaiseHealthChanged(before, ctx);
    }

    /// <summary>The member at full health and alive: a fight's start.</summary>
    internal void Fill()
    {
        Current = Max;
        IsDead = false;
        _member.ClearAbsorbs();
    }

    /// <summary>The member dies whatever its health: a death the log has.</summary>
    internal void Kill(SimulationContext ctx)
    {
        if (IsDead) return;
        Current = 0;
        IsDead = true;
        _member.Die(ctx);
    }

    /// <summary>The dead member is back at <paramref name="share"/> of <see cref="Max"/>, at least 1.</summary>
    internal void Revive(double share)
    {
        Current = Math.Max(1.0, Math.Clamp(share, 0.0, 1.0) * Max);
        IsDead = false;
    }
}
