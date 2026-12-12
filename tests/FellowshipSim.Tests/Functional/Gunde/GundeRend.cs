using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.Functional;

public static class GundeRend
{
    public static double Dealt(StepDriver fight, EnemyTarget? enemy = null)
    {
        fight.Wait(40);
        return fight.Damage("Rend").Where(tick => tick.Target == (enemy ?? fight.Enemy).Name).Sum(tick => tick.Value);
    }

    public static double Of(Action<StepDriver> casts, int[]? talents = null)
    {
        var fight = StepFights.Gunde(talents: talents).WithoutDamageSpread();
        casts(fight);
        return Dealt(fight);
    }

    public static double Added(Action<StepDriver> before, Action<StepDriver> ability, out StepDriver withAbility, int[]? talents = null)
    {
        var rendBefore = Of(before, talents);

        withAbility = StepFights.Gunde(talents: talents).WithoutDamageSpread();
        before(withAbility);
        ability(withAbility);
        return Dealt(withAbility) - rendBefore;
    }
}
