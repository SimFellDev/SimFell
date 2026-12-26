using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

internal readonly record struct CandidateIdentity(CombinationKey Key)
{
    public static CandidateIdentity Of(CombinationKey key) => new(key with { Stats = default, Armor = 0, Capacity = 0 });
}
