using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;

namespace FellowshipSim.Tests.Functional;

public class ArdeosDotTickSpeed
{
    private const double GapTolerance = 0.005;

    private static StepDriver ArdeosFor(string ability, double haste)
    {
        var fight = ability switch
        {
            "Apocalypse" => StepFights.Ardeos(haste: haste, legendaries: [Explosivo.ChestItemId]),
            "Infernal Wave" => StepFights.Ardeos(haste: haste, talents: [CracklingInferno.TalentId], crit: 1.0),
            _ => StepFights.Ardeos(haste: haste),
        };
        if (ability == "Incinerate") fight.Set(Hero.SpiritPoints, 100);
        return fight;
    }

    private static List<double> GapsBetween(IEnumerable<StepEvent> ticks)
    {
        var times = ticks.Select(tick => tick.Time.TotalSeconds).ToList();
        return times.Zip(times.Skip(1), (earlier, later) => later - earlier).ToList();
    }

    [Theory]
    [InlineData("Fire Ball", FireBallDot.EffectId, 2.0, 0.0)]
    [InlineData("Fire Ball", FireBallDot.EffectId, 2.0, 0.2)]
    [InlineData("Fire Ball", FireBallDot.EffectId, 2.0, 0.4)]
    [InlineData("Fire Frogs", FireFrogsDot.EffectId, 3.0, 0.0)]
    [InlineData("Fire Frogs", FireFrogsDot.EffectId, 3.0, 0.2)]
    [InlineData("Fire Frogs", FireFrogsDot.EffectId, 3.0, 0.4)]
    [InlineData("Apocalypse", Explosivo.DamageEffectId, 3.0, 0.0)]
    [InlineData("Apocalypse", Explosivo.DamageEffectId, 3.0, 0.2)]
    [InlineData("Apocalypse", Explosivo.DamageEffectId, 3.0, 0.4)]
    [InlineData("Infernal Wave", CracklingInferno.EffectId, 3.0, 0.0)]
    [InlineData("Infernal Wave", CracklingInferno.EffectId, 3.0, 0.2)]
    [InlineData("Infernal Wave", CracklingInferno.EffectId, 3.0, 0.4)]
    public void Fire_Ball_Fire_Frogs_Explosivo_And_Crackling_Inferno_Tick_At_A_Fixed_Rhythm_Whatever_The_Haste(
        string ability, int effect, double period, double haste)
    {
        var fight = ArdeosFor(ability, haste);

        fight.Cast(ability);
        fight.Wait(40);

        var gaps = GapsBetween(fight.Ticks(effect)).Take(3).ToList();

        using var check = new Checks(fight);
        check.True(gaps.Count >= 2);
        foreach (var gap in gaps) check.Equal(period, gap, GapTolerance);
    }

    [Theory]
    [InlineData("Fire Ball", FireBallDot.EffectId, 2.0, 0.0)]
    [InlineData("Fire Ball", FireBallDot.EffectId, 2.0, 0.2)]
    [InlineData("Fire Ball", FireBallDot.EffectId, 2.0, 0.4)]
    [InlineData("Fire Frogs", FireFrogsDot.EffectId, 3.0, 0.0)]
    [InlineData("Fire Frogs", FireFrogsDot.EffectId, 3.0, 0.2)]
    [InlineData("Fire Frogs", FireFrogsDot.EffectId, 3.0, 0.4)]
    [InlineData("Apocalypse", Explosivo.DamageEffectId, 3.0, 0.0)]
    [InlineData("Apocalypse", Explosivo.DamageEffectId, 3.0, 0.2)]
    [InlineData("Apocalypse", Explosivo.DamageEffectId, 3.0, 0.4)]
    [InlineData("Infernal Wave", CracklingInferno.EffectId, 3.0, 0.0)]
    [InlineData("Infernal Wave", CracklingInferno.EffectId, 3.0, 0.2)]
    [InlineData("Infernal Wave", CracklingInferno.EffectId, 3.0, 0.4)]
    public void Wildfire_Makes_Fire_Ball_Fire_Frogs_Explosivo_And_Crackling_Inferno_Tick_30_Percent_Faster(
        string ability, int effect, double period, double haste)
    {
        var fight = ArdeosFor(ability, haste);

        fight.Cast(ability);
        var wildfireStart = fight.Seconds();
        fight.Cast<Wildfire>();
        fight.Wait(40);

        var wildfireEnd = wildfireStart + 9.0;
        var gaps = GapsBetween(fight.Ticks(effect).Where(tick => tick.Time.TotalSeconds >= wildfireStart
                                                          && tick.Time.TotalSeconds <= wildfireEnd));

        using var check = new Checks(fight);
        check.True(gaps.Count >= 2);
        foreach (var gap in gaps) check.Equal(period / 1.3, gap, GapTolerance);
    }

    [Theory]
    [InlineData("Searing Blaze", SearingBlazeDot.EffectId, 2.0, 0.0, 0.0)]
    [InlineData("Searing Blaze", SearingBlazeDot.EffectId, 2.0, 0.2, 0.0)]
    [InlineData("Searing Blaze", SearingBlazeDot.EffectId, 2.0, 0.4, 0.0)]
    [InlineData("Engulfing Flames", EngulfingFlamesDot.EffectId, 1.5, 0.0, 0.0)]
    [InlineData("Engulfing Flames", EngulfingFlamesDot.EffectId, 1.5, 0.2, 0.0)]
    [InlineData("Engulfing Flames", EngulfingFlamesDot.EffectId, 1.5, 0.4, 0.0)]
    [InlineData("Incinerate", IncinerateDot.EffectId, 3.0, 0.0, 0.3)]
    [InlineData("Incinerate", IncinerateDot.EffectId, 3.0, 0.2, 0.3)]
    [InlineData("Incinerate", IncinerateDot.EffectId, 3.0, 0.4, 0.3)]
    public void Searing_Blaze_Engulfing_Flames_And_Incinerate_Tick_Faster_With_Haste(string ability, int effect, double period,
        double haste, double spiritOfHeroism)
    {
        var fight = ArdeosFor(ability, haste);

        fight.Cast(ability);
        fight.Wait(40);

        var gaps = GapsBetween(fight.Ticks(effect)).Take(3).ToList();

        using var check = new Checks(fight);
        check.True(gaps.Count >= 2);
        foreach (var gap in gaps) check.Equal(period / (1 + haste + spiritOfHeroism), gap, GapTolerance);
    }

    [Theory]
    [InlineData("Searing Blaze", SearingBlazeDot.EffectId, 2.0, 0.0, 0.0)]
    [InlineData("Searing Blaze", SearingBlazeDot.EffectId, 2.0, 0.2, 0.0)]
    [InlineData("Searing Blaze", SearingBlazeDot.EffectId, 2.0, 0.4, 0.0)]
    [InlineData("Engulfing Flames", EngulfingFlamesDot.EffectId, 1.5, 0.0, 0.0)]
    [InlineData("Engulfing Flames", EngulfingFlamesDot.EffectId, 1.5, 0.2, 0.0)]
    [InlineData("Engulfing Flames", EngulfingFlamesDot.EffectId, 1.5, 0.4, 0.0)]
    [InlineData("Incinerate", IncinerateDot.EffectId, 3.0, 0.0, 0.3)]
    [InlineData("Incinerate", IncinerateDot.EffectId, 3.0, 0.2, 0.3)]
    [InlineData("Incinerate", IncinerateDot.EffectId, 3.0, 0.4, 0.3)]
    public void Wildfire_Makes_Searing_Blaze_Engulfing_Flames_And_Incinerate_Tick_30_Percent_Faster_On_Top_Of_Haste(
        string ability, int effect, double period, double haste, double spiritOfHeroism)
    {
        var fight = ArdeosFor(ability, haste);

        fight.Cast(ability);
        var wildfireStart = fight.Seconds();
        fight.Cast<Wildfire>();
        fight.Wait(40);

        var wildfireEnd = wildfireStart + 9.0;
        var gaps = GapsBetween(fight.Ticks(effect).Where(tick => tick.Time.TotalSeconds >= wildfireStart
                                                          && tick.Time.TotalSeconds <= wildfireEnd));

        using var check = new Checks(fight);
        check.True(gaps.Count >= 2);
        foreach (var gap in gaps) check.Equal(period / (1 + haste + spiritOfHeroism) / 1.3, gap, GapTolerance);
    }
}
