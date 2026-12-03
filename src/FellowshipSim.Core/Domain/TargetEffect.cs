namespace FellowshipSim.Core.Domain;

public readonly record struct TargetEffect(SimTime ExpiresAt, int Stacks, int MaxStacks, SimTime Duration)
{
    public static TargetEffect Of(Aura aura) => new(aura.ExpiresAt, aura.Stacks, aura.MaxStacks, aura.Duration);
}
