namespace FellowshipSim.Core.Customization.Legendaries;

public abstract class Legendary
{
    public abstract int LegendaryPowerId { get; }
    public abstract string Name { get; }

    public abstract string HeroName { get; }

    public abstract IReadOnlyList<int> ItemIds { get; }

    public virtual string? Icon => null;

    public virtual bool IsModeled => true;

    public abstract void Bind(Hero hero);
}

