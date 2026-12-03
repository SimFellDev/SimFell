namespace FellowshipSim.Engine.Replay;

public sealed class RawFightHolder(ReadOnlyMemory<byte> rawFight)
{
    private ReadOnlyMemory<byte> _rawFight = rawFight;

    public ReadOnlyMemory<byte> Take()
    {
        var rawFight = _rawFight;
        _rawFight = default;
        return rawFight;
    }
}
