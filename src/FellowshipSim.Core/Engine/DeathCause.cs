namespace FellowshipSim.Core.Engine;

public readonly record struct DeathCause(TallyName Name, int Id)
{
    internal static DeathCause Of(in IncomingHit hit) => new(hit.AbilityTallyName ?? TallyName.Of(hit.AbilityName), hit.AbilityId);
}
