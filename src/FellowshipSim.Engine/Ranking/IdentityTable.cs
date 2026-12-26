namespace FellowshipSim.Engine.Ranking;

internal sealed class IdentityTable<T>(CandidateReader reader, Func<CandidateIdentity, T> create)
{
    private readonly Dictionary<ulong, T> _byChoices = [];
    private readonly Dictionary<CandidateIdentity, T> _byIdentity = [];

    public IReadOnlyCollection<T> Values => _byIdentity.Values;

    public T Of(BagCandidate candidate)
    {
        var choices = reader.IdentityChoices(candidate);
        if (_byChoices.TryGetValue(choices, out var value)) return value;
        var identity = CandidateIdentity.Of(reader.KeyOf(candidate));
        if (!_byIdentity.TryGetValue(identity, out value)) _byIdentity[identity] = value = create(identity);
        return _byChoices[choices] = value;
    }
}
