using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.Functional;

public static class StepForcing
{
    public static ForcedProcs ForceProcs(this StepDriver driver, Func<ProcKey, bool?> force)
    {
        var procs = new ForcedProcs(driver.Context.Outcomes, force);
        driver.Context.Outcomes = procs;
        return procs;
    }

    public static ForcedDurations ForceDurations(this StepDriver driver, Func<EffectDurationRequest, double?> force)
    {
        var durations = new ForcedDurations(driver.Context.Outcomes, force);
        driver.Context.Outcomes = durations;
        return durations;
    }

    public static StepDriver WithoutDamageSpread(this StepDriver driver)
    {
        driver.Context.Outcomes = new NoDamageSpread(driver.Context.Outcomes);
        return driver;
    }

    public static void Cast<T>(this StepDriver driver, bool? crit = null, EnemyTarget? target = null) where T : Ability =>
        driver.Cast(driver.Ability<T>(), crit, target);

    public static void Cast(this StepDriver driver, Ability ability, bool? crit, EnemyTarget? target = null)
    {
        if (crit is not { } forced)
        {
            driver.Cast(ability, target);
            return;
        }
        var crits = CritsOf(driver);
        crits.SetNext(ability, forced);
        try { driver.Cast(ability, target); }
        finally { crits.ClearNext(); }
    }

    private static ForcedCrits CritsOf(StepDriver driver)
    {
        if (driver.Crits is null)
        {
            driver.Crits = new ForcedCrits(driver.Context.Outcomes, driver.Hero);
            driver.Context.Outcomes = driver.Crits;
        }
        return driver.Crits;
    }
}
