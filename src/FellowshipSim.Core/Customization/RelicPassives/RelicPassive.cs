using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.RelicPassives;

public abstract class RelicPassive
{
    public Tunings Tunings { get => field ??= Tunings.Default; internal set => field = Tunings.SetOnce(field, value, this); }

    public abstract int Id { get; }
    public abstract string Name { get; }

    public abstract IReadOnlyList<RelicItem> Items { get; }

    public virtual double GemPowerMultiplier => 1.0;

    public abstract void Bind(Hero hero);
}
