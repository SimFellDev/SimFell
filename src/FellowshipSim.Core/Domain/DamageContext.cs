namespace FellowshipSim.Core.Domain;

public readonly record struct DamageContext(
    Hero Source,
    EnemyTarget? Target,
    int AbilityId,
    string AbilityName,
    TallyName AbilityTallyName,
    double Amount,
    bool IsCrit,
    SimTime Timestamp,
    SimulationContext? SimContext = null,
    double CritChance = -1,
    TallyName? AbilityGroup = null
);

public delegate void DamageDealtHandler(in DamageContext hit);
