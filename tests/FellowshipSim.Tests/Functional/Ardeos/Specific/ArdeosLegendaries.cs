using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;

namespace FellowshipSim.Tests.Functional;

public class ArdeosLegendaries
{

    private static double FirstDetonateHit(bool devouringFlame, int engulfingFlames)
    {
        var fight = StepFights.Ardeos(
            legendaries: devouringFlame ? [DevouringFlame.LegsItemId] : null,
            mainStat: devouringFlame ? 0 : 10).WithoutDamageSpread();

        for (var i = 0; i < engulfingFlames; i++)
        {
            fight.ResetCooldown<EngulfingFlames>();
            fight.Cast<EngulfingFlames>();
        }
        fight.Set(Ardeos.Cinders, 100);

        fight.Cast<Detonate>();

        return fight.Damage<Detonate>()[0].Value;
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Devouring_Flame_Multiplies_Detonate_Damage_1_07_Per_Engulfing_Flames(int engulfingFlames)
    {
        var baseHit = FirstDetonateHit(devouringFlame: false, engulfingFlames: 1);
        var legendaryHit = FirstDetonateHit(devouringFlame: true, engulfingFlames);

        AssertRatio(engulfingFlames * Math.Pow(1.07, engulfingFlames), legendaryHit / baseHit);
    }

    private static List<double> FrogAndToadHits(StepDriver fight) =>
        fight.Ticks(FireFrogAttack.DamageEffectId).Select(hit => hit.Value).Order().ToList();

    [Fact]
    public void Fire_Toad_Gives_Each_Fire_Frog_A_20_Percent_Chance_To_Come_As_A_Toad()
    {
        var fight = StepFights.Ardeos(legendaries: [FireToad.HeadItemId]);
        var procs = fight.ForceProcs(key => key == FireFrogs.ToadProcKey ? false : null);

        fight.Cast<FireFrogs>();

        Assert.Equal([0.2, 0.2, 0.2, 0.2, 0.2], procs.ChancesOf(FireFrogs.ToadProcKey));
    }

    [Fact]
    public void Fire_Toad_Makes_Fire_Frogs_Conjure_One_Toad_Besides_Its_Frogs()
    {
        var fight = StepFights.Ardeos(legendaries: [FireToad.HeadItemId]).WithoutDamageSpread();
        fight.ForceProcs(key => key == FireFrogs.ToadProcKey ? false : null);

        fight.Cast<FireFrogs>();
        fight.Wait(6.0);
        var hits = FrogAndToadHits(fight);
        var frogHit = hits[0];

        using var check = new Checks(fight);
        check.Equal(15, hits.Count(hit => Math.Abs(hit - frogHit) < 1e-9));
        check.Equal(1, hits.Count(hit => hit > frogHit * 1.5));
        check.Equal(16, hits.Count);
    }

    private static void Explode(StepDriver fight, EnemyTarget target) => fight.Ability<FireFrogs>().ToadExplosion!(fight.Context, target);

    [Fact]
    public void Fire_Toad_Explodes_On_Its_Target_For_9_Times_A_Frog_Attack()
    {
        var fight = StepFights.Ardeos(legendaries: [FireToad.HeadItemId]).WithoutDamageSpread();

        fight.HitWith(fight.Ability<FireFrogs>().Attack, fight.Enemy);
        Explode(fight, fight.Enemy);
        var hits = FrogAndToadHits(fight);

        AssertRatio(9.0, hits[^1] / hits[0]);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    [InlineData(12)]
    public void Fire_Toad_Explosion_Hits_The_Enemies_Near_Its_Target_For_5_Times_Sqrt_1_Over_N(int enemies)
    {
        var share = 5.0 * Math.Sqrt(1.0 / enemies);
        var fight = StepFights.Ardeos(enemies: enemies, legendaries: [FireToad.HeadItemId]).WithoutDamageSpread();

        fight.HitWith(fight.Ability<FireFrogs>().Attack, fight.Enemy);
        Explode(fight, fight.Enemy);
        var hits = FrogAndToadHits(fight);
        var frogHit = hits[0];
        var nearbyHits = hits.Where(hit => Math.Abs(hit / frogHit - share) < 0.001).ToList();

        Assert.Equal(enemies - 1, nearbyHits.Count);
    }

    [Fact]
    public void Frog_Squad_Makes_Fire_Toads_Explosion_On_Its_Target_Deal_20_Percent_More()
    {
        double ExplosionHit(params int[] talents)
        {
            var fight = StepFights.Ardeos(talents: talents, legendaries: [FireToad.HeadItemId]).WithoutDamageSpread();

            Explode(fight, fight.Enemy);

            return fight.Ticks(FireFrogAttack.DamageEffectId).Single().Value;
        }

        AssertRatio(1.2, ExplosionHit(FrogSquad.TalentId) / ExplosionHit());
    }

    [Fact]
    public void Frog_Squad_Makes_Fire_Toads_Explosion_On_The_Enemies_Near_Its_Target_Deal_20_Percent_More()
    {
        double NearbyHit(params int[] talents)
        {
            var fight = StepFights.Ardeos(enemies: 4, talents: talents, legendaries: [FireToad.HeadItemId]).WithoutDamageSpread();
            var nearby = fight.Enemies()[1];

            Explode(fight, fight.Enemy);

            return fight.Ticks(FireFrogAttack.DamageEffectId).Single(hit => hit.Target == nearby.Name).Value;
        }

        AssertRatio(1.2, NearbyHit(FrogSquad.TalentId) / NearbyHit());
    }

    [Fact]
    public void Fire_Toad_Explodes_Once_On_Its_Target_And_Every_Nearby_Enemy()
    {
        var fight = StepFights.Ardeos(enemies: 4, legendaries: [FireToad.HeadItemId]).WithoutDamageSpread();

        Explode(fight, fight.Enemy);
        var hits = fight.Ticks(FireFrogAttack.DamageEffectId);

        using var check = new Checks(fight);
        check.Equal(4, hits.Count);
        foreach (var enemy in fight.Enemies())
            check.Equal(1, hits.Count(hit => hit.Target == enemy.Name), what: $"explosions on {enemy.Name}");
    }

    [Fact]
    public void A_Fire_Frog_That_Comes_As_A_Toad_Explodes_Once()
    {
        var fight = StepFights.Ardeos(legendaries: [FireToad.HeadItemId]).WithoutDamageSpread();
        fight.ForceProcs(key => key == FireFrogs.ToadProcKey ? true : null);

        fight.Cast<FireFrogs>();
        fight.Wait(6.0);
        var hits = FrogAndToadHits(fight);

        using var check = new Checks(fight);
        check.Equal(6, hits.Count);
        check.Ratio(1.0, hits[^1] / hits[0]);
    }

    [Fact]
    public void Fire_Toad_Explosion_Leaves_The_Fire_Frogs_Burn()
    {
        var fight = StepFights.Ardeos(legendaries: [FireToad.HeadItemId]);

        Explode(fight, fight.Enemy);
        fight.Wait(6.0);

        Assert.NotEmpty(fight.Ticks(FireFrogsDot.EffectId));
    }

    [Fact]
    public void Explosivo_Gives_Apocalypse_2_Charges()
    {
        var fight = StepFights.Ardeos(legendaries: [Explosivo.ChestItemId]);

        Assert.Equal(2, fight.Charges<Apocalypse>());
    }

    [Fact]
    public void Explosivo_Leaves_Apocalypses_Burn_On_Every_Enemy()
    {
        var fight = StepFights.Ardeos(enemies: 3, legendaries: [Explosivo.ChestItemId]);

        fight.Cast<Apocalypse>();

        using var check = new Checks(fight);
        foreach (var enemy in fight.Enemies())
            check.True(fight.HasDebuff(Explosivo.DamageName, enemy), what: $"burn on {enemy.Name}");
    }

    [Fact]
    public void Explosivos_Burn_Deals_50_Percent_Of_The_Apocalypse_Hit()
    {
        var fight = StepFights.Ardeos(legendaries: [Explosivo.ChestItemId]).WithoutDamageSpread();

        fight.Cast<Apocalypse>();
        fight.Wait(15);

        AssertRatio(0.5, fight.Damage(Explosivo.DamageName).Sum(tick => tick.Value) / fight.Damage<Apocalypse>().Single().Value);
    }

    [Fact]
    public void Explosivos_Burns_Accumulate()
    {
        var fight = StepFights.Ardeos(legendaries: [Explosivo.ChestItemId]).WithoutDamageSpread();

        fight.Cast<Apocalypse>();
        fight.Cast<Apocalypse>();
        fight.Wait(15);

        var hits = fight.Damage<Apocalypse>();
        using var check = new Checks(fight);
        check.Equal(2, hits.Count, what: "Apocalypse hits");
        check.Ratio(0.5, fight.Damage(Explosivo.DamageName).Sum(tick => tick.Value) / hits.Sum(hit => hit.Value));
    }

    [Fact]
    public void Each_Fire_Ball_Takes_8_Seconds_Off_Apocalypses_Cooldown()
    {
        var rate = 1.0;
        double RechargeRemainingAfter(bool fireBall)
        {
            var fight = StepFights.Ardeos(legendaries: [Explosivo.ChestItemId]);
            fight.FillResources();
            fight.Cast<Apocalypse>();
            if (fireBall) fight.Cast<FireBall>();
            fight.WaitUntil(10);
            rate = fight.AccelerationRate<Apocalypse>();
            return fight.RechargeRemaining<Apocalypse>();
        }

        var without = RechargeRemainingAfter(fireBall: false);
        var with = RechargeRemainingAfter(fireBall: true);

        AssertSeconds(8 / rate, without - with);
    }
}
