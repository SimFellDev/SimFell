using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Tests;

/// <summary>A creature script of a hand-made creature: its rules are the test's <see cref="OnBegin"/> and <see cref="OnMembers"/>.</summary>
public sealed class TestCreatureScript(Action<EnemyRun> begin, Func<EnemyRun, CreatureAbilitySlot, ICollection<PartyMember>, bool>? members = null) : CreatureScript
{
    public const int TestCreatureId = 9001;

    public Action<EnemyRun> OnBegin { get; } = begin;

    public Func<EnemyRun, CreatureAbilitySlot, ICollection<PartyMember>, bool>? OnMembers { get; } = members;

    /// <summary>The run <see cref="Begin"/> gave.</summary>
    public EnemyRun? Run { get; private set; }

    public override int CreatureId => TestCreatureId;

    public override void Begin(EnemyRun run)
    {
        Run = run;
        OnBegin(run);
    }

    public override bool Members(EnemyRun run, CreatureAbilitySlot slot, ICollection<PartyMember> members) =>
        OnMembers?.Invoke(run, slot, members) ?? false;

    /// <summary>The abilities that commit at their cast's start.</summary>
    public IReadOnlyList<int> CommitAtStart { get; init; } = [];

    /// <summary>Each ability's end delay.</summary>
    public IReadOnlyDictionary<int, double> EndDelays { get; init; } = new Dictionary<int, double>();

    public override bool CommitsAtCastStart(CreatureAbilitySlot slot) => CommitAtStart.Contains(slot.AbilityId);

    public override double EndDelaySeconds(CreatureAbilitySlot slot) => EndDelays.GetValueOrDefault(slot.AbilityId);
}
