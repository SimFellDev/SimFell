using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;

namespace FellowshipSim.Tests.Functional;

public class ArdeosAbilities
{

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    public void Recasting_Searing_Blaze_Leaves_Its_Tick_Rhythm_Alone(double haste)
    {
        var fight = StepFights.Ardeos(haste: haste);

        fight.Cast<SearingBlaze>();

        fight.Cast<SearingBlaze>();
        fight.Wait(12);

        var ticks = fight.Ticks(SearingBlazeDot.EffectId);
        var period = 2.0 / (1 + haste);

        using var check = new Checks(fight);
        check.True(ticks.Count > 0);
        foreach (var tick in ticks)
        {
            var onRhythm = Math.Round(tick.Time.TotalSeconds / period) * period;
            check.Equal(onRhythm, tick.Time.TotalSeconds, 0.05, what: $"tick at {tick.Time.TotalSeconds:F3}s");
        }
    }

    [Fact]
    public void Two_Engulfing_Flames_Tick_6_Times_Each()
    {
        var fight = StepFights.Ardeos();

        fight.Cast<EngulfingFlames>();
        fight.Cast<EngulfingFlames>();
        fight.Wait(20);

        Assert.Equal(12, fight.Ticks(EngulfingFlamesDot.EffectId).Count);
    }

    [Theory]
    [InlineData(0.0, 0.0, 0.0)]
    [InlineData(0.1, 0.2, 0.0)]
    [InlineData(0.2, 0.0, 0.0)]
    [InlineData(0.0, 0.1, 0.0)]
    [InlineData(0.2, 0.0, 100.0)]
    public void Detonate_Scales_With_Haste_Expertise_And_Main_Stat(double haste, double expertise, double mainStat)
    {
        List<StepEvent> DetonateHits(double haste = 0, double expertise = 0, double mainStat = 0)
        {
            var fight = StepFights.Ardeos(haste: haste, expertise: expertise, mainStat: mainStat).WithoutDamageSpread();

            fight.Cast<SearingBlaze>();
            fight.Set(Ardeos.Cinders, 100);

            fight.Cast<Detonate>();

            return fight.Damage<Detonate>();
        }

        var plainHit = DetonateHits()[0].Value;
        var statsHits = DetonateHits(haste, expertise, mainStat);
        var expected = (1 + haste) * (1 + expertise) * (StatBlock.BasePrimaryStat + mainStat) / StatBlock.BasePrimaryStat;

        using var check = new Checks();
        check.Equal(3, statsHits.Count);
        foreach (var hit in statsHits) check.Ratio(expected, hit.Value / plainHit, what: $"hit at {hit.Time.TotalSeconds:F3}s");
    }

    [Fact]
    public void Detonate_Hits_Each_Enemy_With_An_Effect_3_Times_And_No_Other()
    {
        var fight = StepFights.Ardeos(enemies: 5);

        fight.Cast<SearingBlaze>(target: fight.Enemies()[1]);
        fight.Cast<SearingBlaze>(target: fight.Enemies()[2]);
        fight.Set(Ardeos.Cinders, 100);

        fight.Cast<Detonate>(target: fight.Enemies()[0]);

        using var check = new Checks(fight);
        check.Equal(6, fight.Damage<Detonate>().Count);
        check.Equal(3, fight.Damage<Detonate>().Count(hit => hit.Target == fight.Enemies()[1].Name));
        check.Equal(3, fight.Damage<Detonate>().Count(hit => hit.Target == fight.Enemies()[2].Name));
    }

    [Fact]
    public void Wildfire_Raises_Detonate_Damage_By_30_Percent()
    {
        List<StepEvent> DetonateHits(bool wildfire)
        {
            var fight = StepFights.Ardeos().WithoutDamageSpread();

            fight.Cast<SearingBlaze>();
            fight.Set(Ardeos.Cinders, 100);
            if (wildfire) fight.Cast<Wildfire>();

            fight.Cast<Detonate>();

            return fight.Damage<Detonate>();
        }

        var plainHit = DetonateHits(wildfire: false)[0].Value;
        var wildfireHits = DetonateHits(wildfire: true);

        using var check = new Checks();
        check.Equal(3, wildfireHits.Count);
        foreach (var hit in wildfireHits) check.Ratio(1.3, hit.Value / plainHit, what: $"hit at {hit.Time.TotalSeconds:F3}s");
    }

    [Theory]
    [InlineData("Searing Blaze", 30.0)]
    [InlineData("Engulfing Flames", 9.0)]
    [InlineData("Fire Ball", 12.0)]
    public void Incinerate_Never_Extends_An_Effect_Past_Its_Full_Duration(string effect, double duration)
    {
        var fight = StepFights.Ardeos();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast(effect);

        fight.Cast<Incinerate>();
        var lastHit = fight.DirectHits<Incinerate>().Last().Time.TotalSeconds;
        var end = lastHit + duration;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.HasDebuff(effect));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.HasDebuff(effect));
    }

    [Theory(Skip = "The engine deals half damage on the partial last hit: to check in game before changing it")]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.4)]
    public void Incinerates_Partial_Last_Hit_Deals_Full_Damage(double haste)
    {
        var fight = StepFights.Ardeos(haste: haste).WithoutDamageSpread();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<Incinerate>();

        var hits = fight.DirectHits<Incinerate>();

        using var check = new Checks(fight);
        foreach (var hit in hits) check.Ratio(1.0, hit.Value / hits[0].Value, what: $"hit at {hit.Time.TotalSeconds:F3}s");
    }
}
