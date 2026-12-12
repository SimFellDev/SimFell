using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public static class StepQueries
{
    public static List<StepEvent> Damage(this StepDriver fight, string hit) => fight.EventsOf(StepEventKind.Damage, hit);

    public static List<StepEvent> AllDamage(this StepDriver fight) => fight.Events.Where(e => e.Kind == StepEventKind.Damage).ToList();

    public static List<StepEvent> DamageBetween(this StepDriver fight, SimTime? after = null, SimTime? before = null, string? except = null) =>
        fight.AllDamage().Where(hit => (after is null || hit.Time > after) && (before is null || hit.Time < before) && hit.Name != except).ToList();

    public static List<StepEvent> Crits(this StepDriver fight) => fight.AllDamage().Where(hit => hit.IsCrit).ToList();

    public static List<StepEvent> Damage<T>(this StepDriver fight) where T : Ability => fight.Damage(fight.Ability<T>().Name);

    public static List<StepEvent> Ticks(this StepDriver fight, int effectId) =>
        fight.Events.Where(e => e.Kind == StepEventKind.Damage && e.AbilityId == LogIds.Effect(effectId)).ToList();

    public static List<StepEvent> DirectHits<T>(this StepDriver fight) where T : Ability =>
        fight.Damage<T>().Where(e => e.AbilityId is < LogIds.EffectOffset or >= LogIds.TalentOffset).ToList();

    public static List<double> FirstHitOnEachEnemy(this StepDriver fight, string hit) =>
        fight.Damage(hit).GroupBy(h => h.Target).Select(g => g.First().Value).ToList();

    public static List<StepEvent> Gains(this StepDriver fight, string resource) =>
        fight.EventsOf(StepEventKind.ResourceGained, fight.Resource(resource).Name);

    public static List<StepEvent> Spends(this StepDriver fight, string resource) =>
        fight.EventsOf(StepEventKind.ResourceSpent, fight.Resource(resource).Name);

    public static List<StepEvent> Overflows(this StepDriver fight, string resource) =>
        fight.EventsOf(StepEventKind.ResourceOverflow, fight.Resource(resource).Name);

    public static List<StepEvent> CastsStarted(this StepDriver fight, string ability) =>
        fight.EventsOf(StepEventKind.CastStarted, fight.Ability(ability).Name);

    public static List<StepEvent> CastsCompleted(this StepDriver fight, string ability) =>
        fight.EventsOf(StepEventKind.CastCompleted, fight.Ability(ability).Name);

    public static List<StepEvent> AurasRemoved(this StepDriver fight, AuraDef aura) => fight.EventsOf(StepEventKind.AuraRemoved, aura.Name);

    public static double CompletedAt(this StepDriver fight, string ability) => fight.CastsCompleted(ability).Last().Time.TotalSeconds;

    public static double LastCastDuration(this StepDriver fight, string ability) =>
        (fight.CastsCompleted(ability).Last().Time - fight.CastsStarted(ability).Last().Time).TotalSeconds;

    private static List<StepEvent> EventsOf(this StepDriver fight, StepEventKind kind, string name) =>
        fight.Events.Where(e => e.Kind == kind && e.Name == name).ToList();
}
