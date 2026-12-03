using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Tests.Functional;

public class RimeWintersEmbrace
{
    [Theory]
    [InlineData("Frost Bolt", 3.0, true)]
    [InlineData("Frost Bolt", 3.4, true)]
    [InlineData("Frost Bolt", 3.6, false)]
    [InlineData("Frost Bolt", 4.0, false)]
    [InlineData("Glacial Blast", 3.0, true)]
    [InlineData("Glacial Blast", 3.4, true)]
    [InlineData("Glacial Blast", 3.6, false)]
    [InlineData("Glacial Blast", 4.0, false)]
    [InlineData("Ice Comet", 2.0, true)]
    [InlineData("Ice Comet", 5.2, false)]
    public void A_Cast_Is_Buffed_When_It_Ends_Inside_The_Window(string ability, double castAt, bool buffed)
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();
        plainScenario.RimeOf().WinterOrbs = 2;

        plainScenario.Cast(ability);
        plainScenario.Wait(4.0);
        double plainDamage = plainScenario.Damage(ability).First().Value;

        var embraceScenario = StepFights.Rime().WithoutDamageSpread();
        embraceScenario.RimeOf().WinterOrbs = 2;

        embraceScenario.Cast<BurstingIce>();
        embraceScenario.WaitUntil(castAt);

        embraceScenario.Cast(ability);
        embraceScenario.Wait(4.0);
        double embraceDamage = embraceScenario.Damage(ability).First().Value;

        AssertRatio(buffed ? 1.2 : 1.0, embraceDamage / plainDamage);
    }

    [Fact]
    public void An_Ice_Comet_Cast_Inside_The_Window_Is_Buffed_Though_It_Lands_After()
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();
        plainScenario.RimeOf().WinterOrbs = 2;

        plainScenario.Cast<IceComet>();
        plainScenario.Wait(4.0);
        double plainCometDamage = plainScenario.Damage<IceComet>().Single().Value;

        var embraceScenario = StepFights.Rime().WithoutDamageSpread();
        embraceScenario.RimeOf().WinterOrbs = 2;

        embraceScenario.Cast<BurstingIce>();
        embraceScenario.WaitUntil(4.8);

        embraceScenario.Cast<IceComet>();
        embraceScenario.Wait(4.0);
        var comet = embraceScenario.Damage<IceComet>().Single();
        var windowEnd = embraceScenario.AurasRemoved(BurstingIce.WintersEmbrace).Single().Time;

        using var check = new Checks(embraceScenario);
        check.True(comet.Time > windowEnd, "the comet lands after the window");
        check.Ratio(1.2, comet.Value / plainCometDamage);
    }

    [Theory]
    [InlineData(2.0, 6)]
    [InlineData(4.0, 3)]
    [InlineData(5.2, 0)]
    public void Freezing_Torrent_Ticks_Are_Buffed_While_The_Window_Is_Up(double castAt, int buffedTicks)
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();

        plainScenario.Cast<FreezingTorrent>();
        double plainTickDamage = plainScenario.Damage<FreezingTorrent>().First().Value;

        var embraceScenario = StepFights.Rime().WithoutDamageSpread();

        embraceScenario.Cast<BurstingIce>();
        embraceScenario.WaitUntil(castAt);

        embraceScenario.Cast<FreezingTorrent>();
        var ticks = embraceScenario.Damage<FreezingTorrent>();

        using var check = new Checks(embraceScenario);
        check.Equal(6, ticks.Count, what: "ticks");
        for (int i = 0; i < ticks.Count; i++)
            check.Ratio(i < buffedTicks ? 1.2 : 1.0, ticks[i].Value / plainTickDamage, what: $"tick {i + 1}");
    }

    [Theory]
    [InlineData(0.00, 3)]
    [InlineData(0.25, 3)]
    [InlineData(0.45, 3)]
    [InlineData(0.50, 4)]
    [InlineData(0.55, 4)]
    [InlineData(0.95, 4)]
    [InlineData(1.00, 5)]
    [InlineData(1.05, 5)]
    public void Instant_Casts_Are_Buffed_While_They_Fit_In_The_Window(double haste, int buffedCasts)
    {
        var plainScenario = StepFights.Rime(haste: haste).WithoutDamageSpread();
        plainScenario.RimeOf().WinterOrbs = 2;

        plainScenario.Cast<IceComet>();
        plainScenario.Cast<ColdSnap>();
        plainScenario.Wait(4.0);
        double plainCometDamage = plainScenario.Damage<IceComet>().Single().Value;
        double plainSnapDamage = plainScenario.Damage<ColdSnap>().Single().Value;

        var embraceScenario = StepFights.Rime(haste: haste).WithoutDamageSpread();
        embraceScenario.RimeOf().WinterOrbs = 4;

        embraceScenario.Cast<BurstingIce>();

        embraceScenario.Cast<IceComet>();
        embraceScenario.Cast<IceComet>();
        embraceScenario.Cast<ColdSnap>();
        embraceScenario.Cast<ColdSnap>();
        embraceScenario.Cast<IceComet>();
        embraceScenario.Wait(4.0);
        var comets = embraceScenario.Damage<IceComet>();
        var snaps = embraceScenario.Damage<ColdSnap>();
        double[] ratios =
        [
            comets[0].Value / plainCometDamage,
            comets[1].Value / plainCometDamage,
            snaps[0].Value / plainSnapDamage,
            snaps[1].Value / plainSnapDamage,
            comets[2].Value / plainCometDamage,
        ];

        using var check = new Checks(embraceScenario);
        for (int cast = 0; cast < ratios.Length; cast++)
            check.Ratio(cast < buffedCasts ? 1.2 : 1.0, ratios[cast], what: $"cast {cast + 1}");
    }

    [Theory]
    [InlineData(0.00, false)]
    [InlineData(0.25, false)]
    [InlineData(0.45, false)]
    [InlineData(0.50, true)]
    [InlineData(0.55, true)]
    [InlineData(0.95, true)]
    [InlineData(1.00, true)]
    [InlineData(1.05, true)]
    public void Torrent_Rotation_After_Bursting_Ice_Is_Buffed_While_It_Starts_In_The_Window(double haste, bool secondSnapBuffed)
    {
        var plainTorrentScenario = StepFights.Rime(haste: haste).WithoutDamageSpread();

        plainTorrentScenario.Cast<FreezingTorrent>();
        var plainTicks = plainTorrentScenario.Damage<FreezingTorrent>();

        var plainSnapScenario = StepFights.Rime(haste: haste).WithoutDamageSpread();

        plainSnapScenario.Cast<ColdSnap>();
        double plainSnapDamage = plainSnapScenario.Damage<ColdSnap>().Single().Value;

        var embraceScenario = StepFights.Rime(haste: haste).WithoutDamageSpread();

        embraceScenario.Cast<BurstingIce>();

        embraceScenario.Cast<FreezingTorrent>();
        embraceScenario.Cast<ColdSnap>();
        embraceScenario.Cast<ColdSnap>();
        embraceScenario.Wait(4.0);
        var ticks = embraceScenario.Damage<FreezingTorrent>();
        var snaps = embraceScenario.Damage<ColdSnap>();

        using var check = new Checks(embraceScenario);
        check.Ratio(1.2, snaps[0].Value / plainSnapDamage, what: "first Cold Snap");
        check.Ratio(secondSnapBuffed ? 1.2 : 1.0, snaps[1].Value / plainSnapDamage, what: "second Cold Snap");
        check.Equal(plainTicks.Count, ticks.Count, what: "torrent ticks");
        for (int i = 0; i < Math.Min(ticks.Count, plainTicks.Count); i++)
            check.Ratio(1.2, ticks[i].Value / plainTicks[i].Value, what: $"torrent tick {i + 1}");
    }
}
