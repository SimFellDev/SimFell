using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests;

internal readonly record struct RecordedHeal(int Id, double Raw, PartyMember Member, double Time);
