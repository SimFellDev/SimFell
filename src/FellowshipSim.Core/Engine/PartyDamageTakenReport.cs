namespace FellowshipSim.Core.Engine;

/// <summary>
/// The party's damage taken over a sim's fights, the hero's among it: <see cref="ByAbility"/> has a row for each enemy
/// ability over every member, and <see cref="ByMember"/> a row for each member, the hero first.
/// </summary>
public sealed record PartyDamageTakenReport(IReadOnlyList<PartyDamageTakenRow> ByAbility, IReadOnlyList<PartyDamageTakenRow> ByMember);
