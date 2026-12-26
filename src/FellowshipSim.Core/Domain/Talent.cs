using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Domain;

public abstract class Talent
{
    public Tunings Tunings { get => field ??= Tunings.Default; internal set => field = Tunings.SetOnce(field, value, this); }

    public abstract string Name { get; }
    public abstract int Id { get; }
    public virtual string Description => string.Empty;

    public virtual string? Icon => null;

    public abstract void Bind(Hero hero);
}
