namespace FellowshipSim.Core.Domain;

public interface ITargetEffects
{
    IEnumerable<AuraDef> TargetEffectAuras { get; }

    TargetEffect? FindOn(EnemyTarget target, AuraName name, SimTime now, TargetEffectPick pick = TargetEffectPick.All);
}
