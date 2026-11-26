namespace FellowshipSim.Core.Domain;

/// <summary>
/// The school of a hit on a party member: an effect's asset tag <c>EffectType.Physical</c> or <c>EffectType.Magic</c>. It
/// picks the school term of <see cref="SimulationContext.DealDamageTo"/>.
/// </summary>
public enum DamageSchool
{
    Physical,
    Magic,
}
