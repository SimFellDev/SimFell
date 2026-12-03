using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Tests.Functional;

public class ElarionEventHorizonCooldown
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Event_Horizon_Gives_Cooldown_Acceleration_Equal_To_Haste(double haste)
    {
        var f = StepFights.Elarion(haste: haste);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<EventHorizon>();
        f.Cast<HeartseekerBarrage>();
        double h = haste + 0.3;
        double end = f.CompletedAt("Heartseeker Barrage") + 20.0 / (1 + h);

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<HeartseekerBarrage>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<HeartseekerBarrage>());
    }

    [Fact]
    public void Event_Horizon_Acceleration_Ends_With_Event_Horizon()
    {
        var f = StepFights.Elarion();
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<EventHorizon>();
        double horizonEnd = f.CompletedAt("Event Horizon") + 20.0;
        f.WaitUntil(horizonEnd - 5.0);

        f.Cast<HeartseekerBarrage>();
        double accelerated = (horizonEnd - f.CompletedAt("Heartseeker Barrage")) * 1.3;
        double end = horizonEnd + 20.0 - accelerated;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<HeartseekerBarrage>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<HeartseekerBarrage>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Highwind_Arrow_Haste_Recharge_Adds_To_Event_Horizons_Acceleration(double haste)
    {
        var f = StepFights.Elarion(haste: haste);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<EventHorizon>();
        f.Cast<HighwindArrow>();
        double h = haste + 0.3;
        double end = f.CompletedAt("Highwind Arrow") + 15.0 / ((1 + h) + h);

        f.WaitUntil(end - 0.1);
        Assert.Equal(2, f.Charges<HighwindArrow>());
        f.WaitUntil(end + 0.1);
        Assert.Equal(3, f.Charges<HighwindArrow>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Event_Horizon_Multiplies_Strand_Of_Eternitys_Acceleration(double haste)
    {
        var f = StepFights.Elarion(haste: haste, legendaries: [StarstrikersAscent.ChestItemId]);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<EventHorizon>();
        f.Cast<HeartseekerBarrage>();
        double h = haste + 0.3;
        double end = f.CompletedAt("Heartseeker Barrage") + 20.0 / (1.1 * (1 + h));

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<HeartseekerBarrage>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<HeartseekerBarrage>());
    }

    [Fact]
    public void Legendary_Cooldown_Acceleration_Multiplies_With_Event_Horizons_And_Highwind_Arrows_Acceleration()
    {
        var f = StepFights.Elarion(legendaries: [StarstrikersAscent.ChestItemId]);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<EventHorizon>();
        f.Cast<HighwindArrow>();
        double h = 0.3;
        double rate = (1 + h) * 1.1 + h;
        double end = f.CompletedAt("Highwind Arrow") + 15.0 / rate;

        using var check = new Checks(f);
        check.Equal(rate, f.AccelerationRate<HighwindArrow>());
        f.WaitUntil(end - 0.1);
        check.Equal(2, f.Charges<HighwindArrow>());
        f.WaitUntil(end + 0.1);
        check.Equal(3, f.Charges<HighwindArrow>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Chronoshift_And_Event_Horizon_Cooldown_Acceleration_Multiply(double haste)
    {
        var f = StepFights.Elarion(haste: haste, weaponAbilityId: Chronoshift.AbilityId);

        using var check = new Checks(f);
        f.Apply(Chronoshift.Barrier);
        check.Equal(8.0, f.AccelerationRate<HeartseekerBarrage>());
        f.Apply(EventHorizon.Buff);
        check.Equal(8.0 * (1 + haste), f.AccelerationRate<HeartseekerBarrage>());
        f.Remove(Chronoshift.Barrier);
        check.Equal(1 + haste, f.AccelerationRate<HeartseekerBarrage>());
        f.Remove(EventHorizon.Buff);
        check.Equal(1.0, f.AccelerationRate<HeartseekerBarrage>());
    }

    [Fact]
    public void The_Monarchs_Acceleration_Adds_To_Event_Horizons()
    {
        var f = StepFights.Elarion(glyphs: [new(TheMonarch.GlyphId, Rank: 4)]);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<EventHorizon>();
        double horizonEnd = f.CompletedAt("Event Horizon") + 20.0;
        f.Cast<SkystridersSupremacy>();
        double h = 0.3;
        double during = (1 + h) + 0.12 + 0.001 * h * 100;
        double accelerated = (horizonEnd - f.CompletedAt("Skystrider's Supremacy")) * during;
        double end = horizonEnd + (45.0 - accelerated) / (1 + 0.12);

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<SkystridersSupremacy>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<SkystridersSupremacy>());
    }

    [Fact]
    public void Three_Highwind_Arrows_Recharge_Faster_During_Chronoshift_And_Event_Horizon()
    {
        var f = StepFights.Elarion(weaponAbilityId: Chronoshift.AbilityId);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<EventHorizon>();
        f.Cast<HighwindArrow>();
        double start = f.CompletedAt("Highwind Arrow");
        f.Cast<HighwindArrow>();
        f.Cast<HighwindArrow>();
        f.Cast<Chronoshift>();
        double h = 0.3;
        double outside = (1 + h) * 1.0 + h;
        double during = (1 + h) * 8.0 + h;
        double end = start + 3 + (45 - 3 * during) / outside;

        f.WaitUntil(end - 0.1);
        Assert.Equal(2, f.Charges<HighwindArrow>());
        f.WaitUntil(end + 0.1);
        Assert.Equal(3, f.Charges<HighwindArrow>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Skylit_Grace_Adds_To_Event_Horizon_And_Chronoshift_Acceleration(double haste)
    {
        var f = StepFights.Elarion(haste: haste, talents: [SkylitGrace.TalentId], weaponAbilityId: Chronoshift.AbilityId);

        using var check = new Checks(f);
        f.Apply(SkylitGrace.Buff);
        check.Equal(1 + 1.2, f.AccelerationRate<SkystridersGrace>());
        f.Apply(Chronoshift.Barrier);
        check.Equal(8 + 1.2, f.AccelerationRate<SkystridersGrace>());
        f.Apply(EventHorizon.Buff);
        check.Equal(8 * (1 + haste) + 1.2, f.AccelerationRate<SkystridersGrace>());
        f.Remove(Chronoshift.Barrier);
        check.Equal(1 + haste + 1.2, f.AccelerationRate<SkystridersGrace>());
        f.Remove(SkylitGrace.Buff);
        f.Remove(EventHorizon.Buff);
        check.Equal(1.0, f.AccelerationRate<SkystridersGrace>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Event_Horizon_Highwind_Arrow_Takes_0_5_Seconds_Off_Heartseeker_Barrage(bool horizon)
    {
        var f = StepFights.Elarion();
        if (horizon) f.Apply(EventHorizon.Buff);

        f.Cast<HeartseekerBarrage>();
        f.Cast<HighwindArrow>();
        double end = f.CompletedAt("Heartseeker Barrage") + 20.0 - (horizon ? 0.5 : 0.0);

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<HeartseekerBarrage>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<HeartseekerBarrage>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Event_Horizon_Barrage_Hits_Take_1_5_Seconds_Each_Off_Starfall_Volley(bool horizon)
    {
        var f = StepFights.Elarion();
        if (horizon) f.Apply(EventHorizon.Buff);

        f.Cast<StarfallVolley>();
        f.Cast<HeartseekerBarrage>();
        f.Wait(0.5);
        int arrows = f.Damage<HeartseekerBarrage>().Count;
        double end = f.CompletedAt("Starfall Volley") + 40.0 - (horizon ? 1.5 * arrows : 0.0);

        using var check = new Checks(f);
        check.True(arrows > 0, "the barrage hits");
        f.WaitUntil(end - 0.1);
        check.False(f.IsReady<StarfallVolley>());
        f.WaitUntil(end + 0.1);
        check.True(f.IsReady<StarfallVolley>());
    }

    [Fact]
    public void Event_Horizon_Ending_During_A_Barrage_Takes_Time_Off_Only_For_The_Hits_Before_Its_End()
    {
        var f = StepFights.Elarion();
        f.Apply(EventHorizon.Buff);

        f.Cast<StarfallVolley>();
        f.WaitUntil(19.05);
        f.Cast<HeartseekerBarrage>();
        f.Wait(0.5);
        double horizonEnd = f.AurasRemoved(EventHorizon.Buff).Single().Time.TotalSeconds;
        var hits = f.Damage<HeartseekerBarrage>();
        int hitsDuringHorizon = hits.Count(hit => hit.Time.TotalSeconds < horizonEnd);
        double end = f.CompletedAt("Starfall Volley") + 40.0 - 1.5 * hitsDuringHorizon;

        using var check = new Checks(f);
        check.True(hitsDuringHorizon > 0 && hitsDuringHorizon < hits.Count, "Event Horizon ends during the barrage");
        f.WaitUntil(end - 0.1);
        check.False(f.IsReady<StarfallVolley>());
        f.WaitUntil(end + 0.1);
        check.True(f.IsReady<StarfallVolley>());
    }

    [Fact]
    public void Piercing_Seekers_Ricochets_Take_No_Time_Off_Starfall_Volley()
    {
        var plainScenario = StepFights.Elarion(enemies: 2);
        plainScenario.Apply(EventHorizon.Buff);

        plainScenario.Cast<StarfallVolley>();
        plainScenario.Cast<HeartseekerBarrage>();
        plainScenario.Wait(0.5);
        int targetHits = plainScenario.Damage<HeartseekerBarrage>().Count(hit => hit.Target == plainScenario.Enemy.Name);
        double end = plainScenario.CompletedAt("Starfall Volley") + 40.0 - 1.5 * targetHits;

        var piercingScenario = StepFights.Elarion(enemies: 2, talents: [PiercingSeekers.TalentId]);
        piercingScenario.Apply(EventHorizon.Buff);

        piercingScenario.Cast<StarfallVolley>();
        piercingScenario.Cast<HeartseekerBarrage>();
        piercingScenario.Wait(0.5);
        int ricochets = piercingScenario.Damage<HeartseekerBarrage>().Count(hit => hit.Target != piercingScenario.Enemy.Name);

        using var check = new Checks();
        check.True(ricochets > 0, "the barrage ricochets with Piercing Seekers");
        foreach (var (scenario, with) in new[] { (plainScenario, "without Piercing Seekers"),
                     (piercingScenario, "with Piercing Seekers") })
        {
            scenario.WaitUntil(end - 0.1);
            check.False(scenario.IsReady<StarfallVolley>(), what: $"{with}, ready 0.1s before {end:F3}s");
            scenario.WaitUntil(end + 0.1);
            check.True(scenario.IsReady<StarfallVolley>(), what: $"{with}, ready 0.1s after {end:F3}s");
        }
    }

    [Theory]
    [InlineData(false, 0, 0.70, 3)]
    [InlineData(false, 0, 0.80, 2)]
    [InlineData(false, 0, 0.90, 1)]
    [InlineData(false, 0, 1.00, 0)]
    [InlineData(false, 450, 0.60, 3)]
    [InlineData(false, 450, 0.70, 2)]
    [InlineData(false, 450, 0.80, 1)]
    [InlineData(false, 450, 0.90, 0)]
    [InlineData(false, 1500, 0.40, 3)]
    [InlineData(false, 1500, 0.50, 2)]
    [InlineData(false, 1500, 0.60, 1)]
    [InlineData(false, 1500, 0.70, 0)]
    [InlineData(true, 0, 0.30, 3)]
    [InlineData(true, 0, 0.38, 2)]
    [InlineData(true, 0, 0.46, 1)]
    [InlineData(true, 0, 0.54, 0)]
    [InlineData(true, 450, 0.22, 3)]
    [InlineData(true, 450, 0.30, 2)]
    [InlineData(true, 450, 0.38, 1)]
    [InlineData(true, 450, 0.46, 0)]
    [InlineData(true, 1500, 0.06, 3)]
    [InlineData(true, 1500, 0.14, 2)]
    [InlineData(true, 1500, 0.22, 1)]
    [InlineData(true, 1500, 0.30, 0)]
    public void Starfall_Volley_Reset_After_A_Barrage_During_Event_Horizon_Haste_Breakpoints(bool fusillade, double emeraldPower, double haste,
        int extraGcds)
    {
        using var check = new Checks();
        check.Equal(extraGcds, ExtraGcdsUntilTheVolleyIsReady(fusillade, emeraldPower, haste), what: $"extra global cooldowns at {haste:P0} haste");
        check.Equal(extraGcds + 1, ExtraGcdsUntilTheVolleyIsReady(fusillade, emeraldPower, haste - 0.01),
            what: $"extra global cooldowns at {haste - 0.01:P0} haste");
    }

    private static int ExtraGcdsUntilTheVolleyIsReady(bool fusillade, double emeraldPower, double haste)
    {
        var f = StepFights.Elarion(haste: haste, legendaries: [StarstrikersAscent.ChestItemId], talents: fusillade ? [Fusillade.TalentId] : null,
            gemPower: emeraldPower > 0 ? new() { [GemColor.Emerald] = emeraldPower } : null);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<StarfallVolley>();
        f.Cast<EventHorizon>();
        f.Cast<HeartseekerBarrage>();
        int gcds = 0;
        while (!f.IsReady<StarfallVolley>() && gcds < 20)
        {
            f.Cast<CelestialShot>();
            gcds++;
        }
        return gcds;
    }
}
