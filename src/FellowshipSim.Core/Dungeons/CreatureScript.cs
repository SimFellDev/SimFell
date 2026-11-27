namespace FellowshipSim.Core.Dungeons;

/// <summary>
/// The rules of one creature that its ability slots lack (<see cref="CreatureAbilitySlot"/>): its phase changes, the casts
/// of its abilities no timer casts (<see cref="CreatureActivation.Manual"/>, <see cref="CreatureActivation.OnGameplayEvent"/>,
/// <see cref="CreatureActivation.ChargeBased"/> and slots not <see cref="CreatureAbilitySlot.EnabledByDefault"/>), and the
/// members of its abilities with no target rule. <see cref="Catalog"/> has every class deriving from this one with a public
/// constructor without parameters, by <see cref="CreatureId"/>, and each enemy of that creature casting its slots
/// (<see cref="SimulationContext.StartEnemyActions"/>) has an instance of its own.
/// </summary>
public abstract class CreatureScript
{
    /// <summary>The creature's game ID: its <c>&lt;Name&gt;GameCreature</c> class's <c>ID</c>.</summary>
    public abstract int CreatureId { get; }

    /// <summary>The enemy enters combat: the script's rules from now until it leaves combat.</summary>
    public abstract void Begin(EnemyRun run);

    /// <summary>
    /// The members a cast of <paramref name="slot"/> hits, an ability with no <see cref="CreatureAbilitySlot.Target"/>, into
    /// <paramref name="members"/>. False leaves the slot to <see cref="Engine.EnemyActions"/>: each living member of an
    /// <see cref="CreatureAbilitySlot.Area"/> ability, and none of another.
    /// </summary>
    public virtual bool Members(EnemyRun run, CreatureAbilitySlot slot, ICollection<PartyMember> members) => false;

    /// <summary>
    /// True for an ability whose graph commits it as it activates (<c>K2_CommitAbility</c> before <c>ServerStartCasting</c>):
    /// its slot's cooldown starts at its cast's start. False, as for every ability of a creature with no script, starts it at
    /// the cast's end. The export has no ability's commit position.
    /// </summary>
    public virtual bool CommitsAtCastStart(CreatureAbilitySlot slot) => false;

    /// <summary>
    /// The seconds an ability runs on after its cast, channel and hits, before it ends (a <c>WaitDelayCR</c> before
    /// <c>K2_EndAbility</c> in its graph): the enemy casts nothing else, and its padding starts at the end. 0 for none. The
    /// export has no such delay.
    /// </summary>
    public virtual double EndDelaySeconds(CreatureAbilitySlot slot) => 0;

    /// <summary>
    /// The divisor of each member's raw amount of <paramref name="hit"/> of a cast of <paramref name="slot"/> that hits
    /// <paramref name="members"/> living members: a soak's damage split among the members it hits. 1 for no split.
    /// </summary>
    public virtual double HitDivisor(CreatureAbilitySlot slot, CreatureAbilityHit hit, int members) => 1;

    /// <summary>A new script of creature <paramref name="creatureId"/>; null for a creature with none.</summary>
    public static CreatureScript? For(int creatureId) => Catalog.CreateCreatureScript(creatureId);
}
