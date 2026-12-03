namespace FellowshipSim.Core.Domain;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AbilityAttribute(int id) : Attribute
{
    public int Id { get; } = id;
}
