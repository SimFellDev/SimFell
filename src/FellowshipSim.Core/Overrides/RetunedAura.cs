namespace FellowshipSim.Core.Overrides;

internal sealed class RetunedAura
{
    public RetunedAura(Func<Tunings, AuraDef> make)
    {
        Make = make;
        Compiled = make(Tunings.Default) with { Retuned = this };
    }

    public Func<Tunings, AuraDef> Make { get; }

    public AuraDef Compiled { get; }
}
