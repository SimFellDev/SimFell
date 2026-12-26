namespace FellowshipSim.Core.Import;

public readonly record struct RollItemLevels(int Low, int High)
{
    public int Of(GearRoll roll) => roll == GearRoll.Low ? Low : High;
}
