namespace FellowshipSim.Core.Domain;

public interface ITargetEffects
{
    IEnumerable<string> TargetEffectNames { get; }

    TargetEffect? FindOn(EnemyTarget target, string slug, SimTime now, TargetEffectPick pick = TargetEffectPick.All);
}
