namespace FellowshipSim.Core.Dungeons;

public sealed record EnemyCast(string Ability, double CooldownSeconds, double CastSeconds = EnemyCast.DefaultCastSeconds)
{
    public const double DefaultCastSeconds = 2.5;

    public string? Problem() => this switch
    {
        _ when string.IsNullOrWhiteSpace(Ability) => "the interrupt ability has a name",
        _ when !(CooldownSeconds > 0) => "the cooldown is more than 0 seconds",
        _ when Engine.SimTime.FromSeconds(CooldownSeconds) == Engine.SimTime.Zero => "the cooldown is at least 0.001 seconds",
        _ when !(CastSeconds > 0) || CastSeconds > CooldownSeconds => "the cast time is more than 0 seconds and at most the cooldown",
        _ => null,
    };
}
