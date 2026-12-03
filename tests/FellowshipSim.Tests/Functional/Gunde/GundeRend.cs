using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.Functional;

public static class GundeRend
{
    public static double Dealt(StepDriver f, EnemyTarget? enemy = null)
    {
        f.Wait(40);
        return f.Damage("Rend").Where(tick => tick.Target == (enemy ?? f.Enemy).Name).Sum(tick => tick.Value);
    }

    public static double Of(Action<StepDriver> casts, int[]? talents = null)
    {
        var f = StepFights.Gunde(talents: talents).WithoutDamageSpread();
        casts(f);
        return Dealt(f);
    }

    public static double Added(Action<StepDriver> before, Action<StepDriver> ability, out StepDriver withAbility, int[]? talents = null)
    {
        double rendBefore = Of(before, talents);

        withAbility = StepFights.Gunde(talents: talents).WithoutDamageSpread();
        before(withAbility);
        ability(withAbility);
        return Dealt(withAbility) - rendBefore;
    }
}
