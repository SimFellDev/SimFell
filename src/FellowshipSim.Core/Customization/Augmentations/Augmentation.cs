using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.Augmentations;

public abstract class Augmentation
{
    public Tunings Tunings { get => field ??= Tunings.Default; internal set => field = Tunings.SetOnce(field, value, this); }

    public abstract int Id { get; }
    public abstract string Name { get; }

    public virtual string? Icon => null;

    public int Rank { get; init; } = 1;

    protected double ForRank(IReadOnlyList<double> valuesByRank) => valuesByRank[Math.Clamp(Rank, 1, valuesByRank.Count) - 1];

    public abstract void Bind(Hero hero);
}
