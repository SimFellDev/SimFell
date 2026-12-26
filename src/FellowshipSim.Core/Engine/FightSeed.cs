namespace FellowshipSim.Core.Engine;

public readonly record struct FightSeed(ulong High, ulong Low)
{
    public FightSeed ForParty() => this with { High = SimulationRng.Mix(unchecked(High + SimulationRng.SplitMixIncrement)) };

    internal double LengthRoll => (SimulationRng.Mix(ForParty().High ^ Low) >> SimulationRng.DoubleShift) * SimulationRng.DoubleUnit;
}
