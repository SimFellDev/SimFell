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
    private readonly record struct LabeledScenario(StepDriver Scenario, string With);

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Event_Horizon_Gives_Cooldown_Acceleration_Equal_To_Haste(double haste)
    {
        var fight = StepFights.Elarion(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();
        fight.Cast<HeartseekerBarrage>();
        var totalHaste = haste + 0.3;
        var end = fight.CompletedAt("Heartseeker Barrage") + 20.0 / (1 + totalHaste);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<HeartseekerBarrage>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<HeartseekerBarrage>());
    }

    [Fact]
    public void Event_Horizon_Acceleration_Ends_With_Event_Horizon()
    {
        var fight = StepFights.Elarion();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();
        var horizonEnd = fight.CompletedAt("Event Horizon") + 20.0;
        fight.WaitUntil(horizonEnd - 5.0);

        fight.Cast<HeartseekerBarrage>();
        var accelerated = (horizonEnd - fight.CompletedAt("Heartseeker Barrage")) * 1.3;
        var end = horizonEnd + 20.0 - accelerated;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<HeartseekerBarrage>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<HeartseekerBarrage>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Highwind_Arrow_Haste_Recharge_Adds_To_Event_Horizons_Acceleration(double haste)
    {
        var fight = StepFights.Elarion(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();
        fight.Cast<HighwindArrow>();
        var totalHaste = haste + 0.3;
        var end = fight.CompletedAt("Highwind Arrow") + 15.0 / ((1 + totalHaste) + totalHaste);

        fight.WaitUntil(end - 0.1);
        Assert.Equal(2, fight.Charges<HighwindArrow>());
        fight.WaitUntil(end + 0.1);
        Assert.Equal(3, fight.Charges<HighwindArrow>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Event_Horizon_Multiplies_Strand_Of_Eternitys_Acceleration(double haste)
    {
        var fight = StepFights.Elarion(haste: haste, legendaries: [StarstrikersAscent.ChestItemId]);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();
        fight.Cast<HeartseekerBarrage>();
        var totalHaste = haste + 0.3;
        var end = fight.CompletedAt("Heartseeker Barrage") + 20.0 / (1.1 * (1 + totalHaste));

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<HeartseekerBarrage>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<HeartseekerBarrage>());
    }

    [Fact]
    public void Legendary_Cooldown_Acceleration_Multiplies_With_Event_Horizons_And_Highwind_Arrows_Acceleration()
    {
        var fight = StepFights.Elarion(legendaries: [StarstrikersAscent.ChestItemId]);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();
        fight.Cast<HighwindArrow>();
        var totalHaste = 0.3;
        var rate = (1 + totalHaste) * 1.1 + totalHaste;
        var end = fight.CompletedAt("Highwind Arrow") + 15.0 / rate;

        using var check = new Checks(fight);
        check.Equal(rate, fight.AccelerationRate<HighwindArrow>());
        fight.WaitUntil(end - 0.1);
        check.Equal(2, fight.Charges<HighwindArrow>());
        fight.WaitUntil(end + 0.1);
        check.Equal(3, fight.Charges<HighwindArrow>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Chronoshift_And_Event_Horizon_Cooldown_Acceleration_Multiply(double haste)
    {
        var fight = StepFights.Elarion(haste: haste, weaponAbilityId: Chronoshift.AbilityId);

        using var check = new Checks(fight);
        fight.Apply(Chronoshift.Barrier);
        check.Equal(8.0, fight.AccelerationRate<HeartseekerBarrage>());
        fight.Apply(EventHorizon.Buff);
        check.Equal(8.0 * (1 + haste), fight.AccelerationRate<HeartseekerBarrage>());
        fight.Remove(Chronoshift.Barrier);
        check.Equal(1 + haste, fight.AccelerationRate<HeartseekerBarrage>());
        fight.Remove(EventHorizon.Buff);
        check.Equal(1.0, fight.AccelerationRate<HeartseekerBarrage>());
    }

    [Fact]
    public void The_Monarchs_Acceleration_Adds_To_Event_Horizons()
    {
        var fight = StepFights.Elarion(glyphs: [new(TheMonarch.GlyphId, Rank: 4)]);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();
        var horizonEnd = fight.CompletedAt("Event Horizon") + 20.0;
        fight.Cast<SkystridersSupremacy>();
        var totalHaste = 0.3;
        var during = (1 + totalHaste) + 0.12 + 0.001 * totalHaste * 100;
        var accelerated = (horizonEnd - fight.CompletedAt("Skystrider's Supremacy")) * during;
        var end = horizonEnd + (45.0 - accelerated) / (1 + 0.12);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<SkystridersSupremacy>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<SkystridersSupremacy>());
    }

    [Fact]
    public void Three_Highwind_Arrows_Recharge_Faster_During_Chronoshift_And_Event_Horizon()
    {
        var fight = StepFights.Elarion(weaponAbilityId: Chronoshift.AbilityId);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();
        fight.Cast<HighwindArrow>();
        var start = fight.CompletedAt("Highwind Arrow");
        fight.Cast<HighwindArrow>();
        fight.Cast<HighwindArrow>();
        fight.Cast<Chronoshift>();
        var totalHaste = 0.3;
        var outside = (1 + totalHaste) * 1.0 + totalHaste;
        var during = (1 + totalHaste) * 8.0 + totalHaste;
        var end = start + 3 + (45 - 3 * during) / outside;

        fight.WaitUntil(end - 0.1);
        Assert.Equal(2, fight.Charges<HighwindArrow>());
        fight.WaitUntil(end + 0.1);
        Assert.Equal(3, fight.Charges<HighwindArrow>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Skylit_Grace_Adds_To_Event_Horizon_And_Chronoshift_Acceleration(double haste)
    {
        var fight = StepFights.Elarion(haste: haste, talents: [SkylitGrace.TalentId], weaponAbilityId: Chronoshift.AbilityId);

        using var check = new Checks(fight);
        fight.Apply(SkylitGrace.Buff);
        check.Equal(1 + 1.2, fight.AccelerationRate<SkystridersGrace>());
        fight.Apply(Chronoshift.Barrier);
        check.Equal(8 + 1.2, fight.AccelerationRate<SkystridersGrace>());
        fight.Apply(EventHorizon.Buff);
        check.Equal(8 * (1 + haste) + 1.2, fight.AccelerationRate<SkystridersGrace>());
        fight.Remove(Chronoshift.Barrier);
        check.Equal(1 + haste + 1.2, fight.AccelerationRate<SkystridersGrace>());
        fight.Remove(SkylitGrace.Buff);
        fight.Remove(EventHorizon.Buff);
        check.Equal(1.0, fight.AccelerationRate<SkystridersGrace>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Event_Horizon_Highwind_Arrow_Takes_0_5_Seconds_Off_Heartseeker_Barrage(bool horizon)
    {
        var fight = StepFights.Elarion();
        if (horizon) fight.Apply(EventHorizon.Buff);

        fight.Cast<HeartseekerBarrage>();
        fight.Cast<HighwindArrow>();
        var end = fight.CompletedAt("Heartseeker Barrage") + 20.0 - (horizon ? 0.5 : 0.0);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<HeartseekerBarrage>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<HeartseekerBarrage>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Event_Horizon_Barrage_Hits_Take_1_5_Seconds_Each_Off_Starfall_Volley(bool horizon)
    {
        var fight = StepFights.Elarion();
        if (horizon) fight.Apply(EventHorizon.Buff);

        fight.Cast<StarfallVolley>();
        fight.Cast<HeartseekerBarrage>();
        fight.Wait(0.5);
        var arrows = fight.Damage<HeartseekerBarrage>().Count;
        var end = fight.CompletedAt("Starfall Volley") + 40.0 - (horizon ? 1.5 * arrows : 0.0);

        using var check = new Checks(fight);
        check.True(arrows > 0, "the barrage hits");
        fight.WaitUntil(end - 0.1);
        check.False(fight.IsReady<StarfallVolley>());
        fight.WaitUntil(end + 0.1);
        check.True(fight.IsReady<StarfallVolley>());
    }

    [Fact]
    public void Event_Horizon_Ending_During_A_Barrage_Takes_Time_Off_Only_For_The_Hits_Before_Its_End()
    {
        var fight = StepFights.Elarion();
        fight.Apply(EventHorizon.Buff);

        fight.Cast<StarfallVolley>();
        fight.WaitUntil(19.05);
        fight.Cast<HeartseekerBarrage>();
        fight.Wait(0.5);
        var horizonEnd = fight.AurasRemoved(EventHorizon.Buff).Single().Time.TotalSeconds;
        var hits = fight.Damage<HeartseekerBarrage>();
        var hitsDuringHorizon = hits.Count(hit => hit.Time.TotalSeconds < horizonEnd);
        var end = fight.CompletedAt("Starfall Volley") + 40.0 - 1.5 * hitsDuringHorizon;

        using var check = new Checks(fight);
        check.True(hitsDuringHorizon > 0 && hitsDuringHorizon < hits.Count, "Event Horizon ends during the barrage");
        fight.WaitUntil(end - 0.1);
        check.False(fight.IsReady<StarfallVolley>());
        fight.WaitUntil(end + 0.1);
        check.True(fight.IsReady<StarfallVolley>());
    }

    [Fact]
    public void Piercing_Seekers_Ricochets_Take_No_Time_Off_Starfall_Volley()
    {
        var plainScenario = StepFights.Elarion(enemies: 2);
        plainScenario.Apply(EventHorizon.Buff);

        plainScenario.Cast<StarfallVolley>();
        plainScenario.Cast<HeartseekerBarrage>();
        plainScenario.Wait(0.5);
        var targetHits = plainScenario.Damage<HeartseekerBarrage>().Count(hit => hit.Target == plainScenario.Enemy.Name);
        var end = plainScenario.CompletedAt("Starfall Volley") + 40.0 - 1.5 * targetHits;

        var piercingScenario = StepFights.Elarion(enemies: 2, talents: [PiercingSeekers.TalentId]);
        piercingScenario.Apply(EventHorizon.Buff);

        piercingScenario.Cast<StarfallVolley>();
        piercingScenario.Cast<HeartseekerBarrage>();
        piercingScenario.Wait(0.5);
        var ricochets = piercingScenario.Damage<HeartseekerBarrage>().Count(hit => hit.Target != piercingScenario.Enemy.Name);

        using var check = new Checks();
        check.True(ricochets > 0, "the barrage ricochets with Piercing Seekers");
        foreach (var (scenario, with) in new[] { new LabeledScenario(plainScenario, "without Piercing Seekers"),
                     new LabeledScenario(piercingScenario, "with Piercing Seekers") })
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
        var fight = StepFights.Elarion(haste: haste, legendaries: [StarstrikersAscent.ChestItemId], talents: fusillade ? [Fusillade.TalentId] : null,
            gemPower: emeraldPower > 0 ? new() { [GemColor.Emerald] = emeraldPower } : null);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<StarfallVolley>();
        fight.Cast<EventHorizon>();
        fight.Cast<HeartseekerBarrage>();
        var gcds = 0;
        while (!fight.IsReady<StarfallVolley>() && gcds < 20)
        {
            fight.Cast<CelestialShot>();
            gcds++;
        }
        return gcds;
    }
}
