namespace FellowshipSim.Core.Heroes.Mara.Abilities;

[Ability(2309)]
public partial class StealthSkitteringBlades
{
    public new const string AbilityName = "Stealth Skittering Blades";

    public StealthSkitteringBlades(Mara owner) : base(owner, AbilityId, AbilityName)
    {
        RequiresStealth = true;
        Hit += (in hit) =>
        {
            if (hit.SimContext is { } ctx && hit.Target != null) Mara.VolatilePoison.ApplyTo(ctx, hit.Target);
        };
    }
}
