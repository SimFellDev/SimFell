namespace FellowshipSim.Core.Import;

public readonly record struct GearRolls(int Low, int High)
{
    public int Total => Low + High;

    public int Of(GearRoll roll) => roll == GearRoll.Low ? Low : High;
}
