namespace FellowshipSim.Core.Domain;

/// <summary>
/// One member of a fight's party (<see cref="SimulationContext.Party"/>): its spec, its actor (the <see cref="Domain.Hero"/>
/// for the hero, a <see cref="PartyActor"/> for another member), its <see cref="Health"/> and its hero record.
/// </summary>
public sealed class PartyMember
{
    internal PartyMember(PartyMemberSpec spec, Actor actor, GameHeroRecord record, bool takesDamage)
    {
        Spec = spec;
        Actor = actor;
        Record = record;
        TakesDamage = takesDamage;
        Health = new Health(this);
    }

    public PartyMemberSpec Spec { get; }

    /// <summary>The hero for the hero's member, a <see cref="PartyActor"/> for another member.</summary>
    public Actor Actor { get; }

    public Health Health { get; }

    /// <summary>The record of the member's hero.</summary>
    public GameHeroRecord Record { get; }

    /// <summary>True for the hero's member.</summary>
    public bool IsHero => Actor is Hero;

    /// <summary>
    /// True when hits on the member reach its health: the hero, and every member in a sim of a hero with role
    /// <see cref="Role.Healer"/>. A member with it false is a place in an enemy's target rule alone.
    /// </summary>
    public bool TakesDamage { get; }

    /// <summary>
    /// Raised as a loss would take the member to 0 health, before it dies. A handler returning true keeps the member at 1
    /// health for that loss; the next loss to 0 asks the handlers again.
    /// </summary>
    public event Func<PartyMember, SimulationContext, bool>? BeforeDeath;

    /// <summary>Raised as the member dies, once its cast, channel and auras have ended.</summary>
    public event Action<PartyMember, SimulationContext>? Died;

    /// <summary>Raised as the member is revived (<see cref="SimulationContext.Revive"/>).</summary>
    public event Action<PartyMember, SimulationContext>? Revived;

    /// <summary>True when a <see cref="BeforeDeath"/> handler keeps the member at 1 health; the first one that does ends the asking.</summary>
    internal bool KeptFromDeath(SimulationContext ctx)
    {
        if (BeforeDeath == null) return false;
        foreach (Func<PartyMember, SimulationContext, bool> handler in BeforeDeath.GetInvocationList())
        {
            if (handler(this, ctx)) return true;
        }
        return false;
    }

    /// <summary>
    /// The member dies: the hero's cast and channel end and <see cref="Domain.Hero.OnDied"/> is raised, then every aura on the
    /// actor ends but those of <see cref="AuraDef.KeepsOnDeath"/>, the hero's passive and situational auras and the
    /// engine's own (no log ID), and <see cref="Died"/> is raised.
    /// </summary>
    internal void Die(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        if (Actor is Hero hero)
        {
            if (hero.CurrentCast != null) ctx.CancelCast(hero);
            if (hero.CurrentChannel != null) ctx.StopChannel(hero);
            hero.TriggerDied(ctx);
            foreach (var aura in hero.Auras.Active(now).ToList())
            {
                if (aura.LogId <= 0 || aura.Def.KeepsOnDeath || hero.PassiveAuras.Contains(aura.Def) || hero.SituationalAuras.Contains(aura.Def)) continue;
                hero.Auras.Remove(aura.Def, now);
            }
        }
        else
        {
            foreach (var aura in Actor.Auras.Active(now).ToList())
            {
                if (!aura.Def.KeepsOnDeath) Actor.Auras.Remove(aura.Def, now);
            }
        }
        Died?.Invoke(this, ctx);
    }

    internal void RaiseRevived(SimulationContext ctx) => Revived?.Invoke(this, ctx);
}
