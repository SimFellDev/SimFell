namespace FellowshipSim.Core.Domain;

public sealed class BadLuckProc(string procKey)
{
    public string ProcKey { get; } = procKey;

    public override string ToString() => ProcKey;
}
