namespace FellowshipSim.Core.APL.Expressions;

internal static class AuraLookup
{
    public static TargetEffect? On(Hero hero, EnemyTarget enemy, AuraName name, SimTime now, TargetEffectPick pick = TargetEffectPick.All) =>
        hero is ITargetEffects effects && effects.FindOn(enemy, name, now, pick) is { } effect ? effect
        : enemy.Auras.FindActive(name, now) is { } aura ? TargetEffect.Of(aura) : null;

    public static TargetEffect? On(Hero hero, EnemyTarget enemy, AuraName name, SimTime now, TargetEffectPick pick, ref AuraSearch search) =>
        hero is ITargetEffects effects && effects.FindOn(enemy, name, now, pick) is { } effect ? effect
        : search.Find(enemy.Auras, name, now) is { } aura ? TargetEffect.Of(aura) : null;

    public static SimTime? ExpiryAcross(Hero hero, SimulationContext ctx, AuraName name, AplEnemyAggregate aggregate, SimTime now)
    {
        var pick = aggregate == AplEnemyAggregate.Min ? TargetEffectPick.ExpiresFirst : TargetEffectPick.All;
        SimTime? found = null;
        foreach (var enemy in ctx.ActiveEnemies)
        {
            if (On(hero, enemy, name, now, pick) is not { } effect) continue;
            if (found is not { } best || (aggregate == AplEnemyAggregate.Min ? effect.ExpiresAt < best : effect.ExpiresAt > best)) found = effect.ExpiresAt;
        }
        return found;
    }
}
