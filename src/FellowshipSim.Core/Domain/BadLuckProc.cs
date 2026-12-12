namespace FellowshipSim.Core.Domain;

public sealed class BadLuckProc(ProcKey procKey)
{
    public ProcKey ProcKey { get; } = procKey;

    public override string ToString() => ProcKey.Name;
}
