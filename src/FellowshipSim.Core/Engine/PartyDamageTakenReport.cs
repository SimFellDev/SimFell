namespace FellowshipSim.Core.Engine;

public sealed record PartyDamageTakenReport(IReadOnlyList<PartyDamageTakenRow> ByAbility, IReadOnlyList<PartyDamageTakenRow> ByMember);
