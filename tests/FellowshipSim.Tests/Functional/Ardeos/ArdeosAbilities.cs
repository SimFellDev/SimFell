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
        var f = StepFights.Ardeos(haste: haste);

        f.Cast<SearingBlaze>();

        f.Cast<SearingBlaze>();
        f.Wait(12);

        var ticks = f.Ticks(SearingBlazeDot.EffectId);
        double period = 2.0 / (1 + haste);

        using var check = new Checks(f);
        check.True(ticks.Count > 0);
        foreach (var tick in ticks)
        {
            double onRhythm = Math.Round(tick.Time.TotalSeconds / period) * period;
            check.Equal(onRhythm, tick.Time.TotalSeconds, 0.05, what: $"tick at {tick.Time.TotalSeconds:F3}s");
        }
    }

    [Fact]
    public void Two_Engulfing_Flames_Tick_6_Times_Each()
    {
        var f = StepFights.Ardeos();

        f.Cast<EngulfingFlames>();
        f.Cast<EngulfingFlames>();
        f.Wait(20);

        Assert.Equal(12, f.Ticks(EngulfingFlamesDot.EffectId).Count);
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
            var f = StepFights.Ardeos(haste: haste, expertise: expertise, mainStat: mainStat).WithoutDamageSpread();

            f.Cast<SearingBlaze>();
            f.Set(Ardeos.Cinders, 100);

            f.Cast<Detonate>();

            return f.Damage<Detonate>();
        }

        double plainHit = DetonateHits()[0].Value;
        var statsHits = DetonateHits(haste, expertise, mainStat);
        double expected = (1 + haste) * (1 + expertise) * (StatBlock.BasePrimaryStat + mainStat) / StatBlock.BasePrimaryStat;

        using var check = new Checks();
        check.Equal(3, statsHits.Count);
        foreach (var hit in statsHits) check.Ratio(expected, hit.Value / plainHit, what: $"hit at {hit.Time.TotalSeconds:F3}s");
    }

    [Fact]
    public void Detonate_Hits_Each_Enemy_With_An_Effect_3_Times_And_No_Other()
    {
        var f = StepFights.Ardeos(enemies: 5);

        f.Cast<SearingBlaze>(target: f.Enemies()[1]);
        f.Cast<SearingBlaze>(target: f.Enemies()[2]);
        f.Set(Ardeos.Cinders, 100);

        f.Cast<Detonate>(target: f.Enemies()[0]);

        using var check = new Checks(f);
        check.Equal(6, f.Damage<Detonate>().Count);
        check.Equal(3, f.Damage<Detonate>().Count(hit => hit.Target == f.Enemies()[1].Name));
        check.Equal(3, f.Damage<Detonate>().Count(hit => hit.Target == f.Enemies()[2].Name));
    }

    [Fact]
    public void Wildfire_Raises_Detonate_Damage_By_30_Percent()
    {
        List<StepEvent> DetonateHits(bool wildfire)
        {
            var f = StepFights.Ardeos().WithoutDamageSpread();

            f.Cast<SearingBlaze>();
            f.Set(Ardeos.Cinders, 100);
            if (wildfire) f.Cast<Wildfire>();

            f.Cast<Detonate>();

            return f.Damage<Detonate>();
        }

        double plainHit = DetonateHits(wildfire: false)[0].Value;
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
        var f = StepFights.Ardeos();
        f.Set(Hero.SpiritPoints, 100);

        f.Cast(effect);

        f.Cast<Incinerate>();
        double lastHit = f.DirectHits<Incinerate>().Last().Time.TotalSeconds;
        double end = lastHit + duration;

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff(effect));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff(effect));
    }

    [Theory(Skip = "The engine deals half damage on the partial last hit: to check in game before changing it")]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.4)]
    public void Incinerates_Partial_Last_Hit_Deals_Full_Damage(double haste)
    {
        var f = StepFights.Ardeos(haste: haste).WithoutDamageSpread();
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<Incinerate>();

        var hits = f.DirectHits<Incinerate>();

        using var check = new Checks(f);
        foreach (var hit in hits) check.Ratio(1.0, hit.Value / hits[0].Value, what: $"hit at {hit.Time.TotalSeconds:F3}s");
    }
}
