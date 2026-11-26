namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// The class of an enemy ability's hits on the tank in the measure's file: an auto attack slot's hit, another hit of
/// <see cref="Core.Domain.DamageSchool.Physical"/>, or a hit of <see cref="Core.Domain.DamageSchool.Magic"/>.
/// </summary>
public enum EnemyDamageClass
{
    PhysicalAutoAttack,
    Physical,
    Magic,
}
