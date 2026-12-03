using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public sealed class ForcedCrits : OutcomeSourceDecorator
{
    private readonly Dictionary<string, bool> _byAbility = new();
    private (string Ability, bool Crit)? _next;

    public ForcedCrits(IOutcomeSource inner, Hero hero) : base(inner)
    {
        hero.OnCastStarted += (ability, _, _) =>
        {
            _byAbility.Remove(ability.Name);
            if (_next is { } next && next.Ability == ability.Name) _byAbility[ability.Name] = next.Crit;
        };
    }

    public void SetNext(Ability ability, bool crit) => _next = (ability.Name, crit);

    public void ClearNext() => _next = null;

    public override HitOutcome ResolveHit(in HitRequest hit, SimulationContext ctx)
    {
        var outcome = Inner.ResolveHit(hit, ctx);
        if (outcome.Missed || !hit.CanCrit || hit.ForcedCrit.HasValue) return outcome;
        return _byAbility.TryGetValue(hit.AbilityName, out bool crit) ? outcome with { IsCrit = crit } : outcome;
    }
}
