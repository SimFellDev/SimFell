namespace FellowshipSim.Core.Engine;

public readonly record struct FightSeeds(RunSeed Run, RunPart Part = RunPart.Sims, int Round = 0, int Build = 0, int FirstFight = 0)
{
    private const int PartShift = 56;

    private const int RoundShift = 32;

    private const int MostRounds = 1 << (PartShift - RoundShift);

    public static FightSeeds New() => new(RunSeed.New());

    public static FightSeeds Of(RunSeed run) => new(run);

    public FightSeed this[int fight]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)Round, (uint)MostRounds, nameof(Round));
            var key = Run.Key;
            var place = (ulong)Part << PartShift | (ulong)Round << RoundShift | unchecked((uint)Build);
            var high = SimulationRng.Mix(SimulationRng.Mix(key.High) ^ place);
            return new FightSeed(high, SimulationRng.Mix(unchecked(SimulationRng.Mix(key.Low ^ high) + (ulong)((long)FirstFight + fight))));
        }
    }
}
