namespace FellowshipSim.Core.Domain;

/// <summary>The class of an ability's <c>TargetAcquisitionPolicy</c>: the actors a cast considers (game data <c>targetAcquisition</c>).</summary>
public enum CreatureTargetAcquisition
{
    AIThreat,
    Self,
    SphereAoe,
    AllCharactersWithOfFaction,
    BossArea,
}
