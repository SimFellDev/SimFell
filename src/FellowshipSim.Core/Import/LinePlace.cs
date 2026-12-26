namespace FellowshipSim.Core.Import;

public readonly record struct LinePlace(int Start, int Length)
{
    public bool Contains(int at) => at >= Start && at < Start + Length;

    public LinePlace After(int length) => this with { Start = Start + length };
}
