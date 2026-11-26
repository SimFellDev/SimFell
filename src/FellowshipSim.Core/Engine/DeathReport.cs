namespace FellowshipSim.Core.Engine;

/// <summary>
/// One death of a party member in a sim's typical fight: its time (seconds into the fight), the member's name, and the
/// name and ID of the enemy ability whose hit killed it (<see cref="DeathCauseReport.NoHitName"/> and 0 for a death with no
/// hit).
/// </summary>
public sealed record DeathReport(double Time, string Member, string Name, int Id);
