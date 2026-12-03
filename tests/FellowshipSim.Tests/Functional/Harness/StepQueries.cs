using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public static class StepQueries
{
    public static List<StepEvent> Damage(this StepDriver f, string hit) => f.EventsOf(StepEventKind.Damage, hit);

    public static List<StepEvent> AllDamage(this StepDriver f) => f.Events.Where(e => e.Kind == StepEventKind.Damage).ToList();

    public static List<StepEvent> DamageBetween(this StepDriver f, SimTime? after = null, SimTime? before = null, string? except = null) =>
        f.AllDamage().Where(hit => (after is null || hit.Time > after) && (before is null || hit.Time < before) && hit.Name != except).ToList();

    public static List<StepEvent> Crits(this StepDriver f) => f.AllDamage().Where(hit => hit.IsCrit).ToList();

    public static List<StepEvent> Damage<T>(this StepDriver f) where T : Ability => f.Damage(f.Ability<T>().Name);

    public static List<StepEvent> Ticks(this StepDriver f, int effectId) =>
        f.Events.Where(e => e.Kind == StepEventKind.Damage && e.AbilityId == LogIds.Effect(effectId)).ToList();

    public static List<StepEvent> DirectHits<T>(this StepDriver f) where T : Ability =>
        f.Damage<T>().Where(e => e.AbilityId is < LogIds.EffectOffset or >= LogIds.TalentOffset).ToList();

    public static List<double> FirstHitOnEachEnemy(this StepDriver f, string hit) =>
        f.Damage(hit).GroupBy(h => h.Target).Select(g => g.First().Value).ToList();

    public static List<StepEvent> Gains(this StepDriver f, string resource) =>
        f.EventsOf(StepEventKind.ResourceGained, f.Resource(resource).Name);

    public static List<StepEvent> Spends(this StepDriver f, string resource) =>
        f.EventsOf(StepEventKind.ResourceSpent, f.Resource(resource).Name);

    public static List<StepEvent> Overflows(this StepDriver f, string resource) =>
        f.EventsOf(StepEventKind.ResourceOverflow, f.Resource(resource).Name);

    public static List<StepEvent> CastsStarted(this StepDriver f, string ability) =>
        f.EventsOf(StepEventKind.CastStarted, f.Ability(ability).Name);

    public static List<StepEvent> CastsCompleted(this StepDriver f, string ability) =>
        f.EventsOf(StepEventKind.CastCompleted, f.Ability(ability).Name);

    public static List<StepEvent> AurasRemoved(this StepDriver f, AuraDef aura) => f.EventsOf(StepEventKind.AuraRemoved, aura.Name);

    public static double CompletedAt(this StepDriver f, string ability) => f.CastsCompleted(ability).Last().Time.TotalSeconds;

    public static double LastCastDuration(this StepDriver f, string ability) =>
        (f.CastsCompleted(ability).Last().Time - f.CastsStarted(ability).Last().Time).TotalSeconds;

    private static List<StepEvent> EventsOf(this StepDriver f, StepEventKind kind, string name) =>
        f.Events.Where(e => e.Kind == kind && e.Name == name).ToList();
}
