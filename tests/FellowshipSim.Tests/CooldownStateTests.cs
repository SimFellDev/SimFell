using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class CooldownStateTests
{
    private static SimTime At(double seconds) => SimTime.FromSeconds(seconds);

    [Theory]
    [InlineData(1.0004, 1.0)]
    [InlineData(0.9996, 1.0)]
    [InlineData(1.0006, 1.001)]
    public void A_Charge_Is_Back_At_Its_NextChargeAt_And_Not_Before(double rechargeSeconds, double backAt)
    {
        var cooldown = new CooldownState(maxCharges: 1);
        cooldown.Spend(At(0), rechargeSeconds);

        Assert.Equal(At(backAt), cooldown.NextChargeAt);
        Assert.Equal(0, cooldown.ChargesAt(At(backAt - 0.001)));
        Assert.Equal(1, cooldown.ChargesAt(At(backAt)));
    }

    [Fact]
    public void A_Reduction_While_Ready_Is_Not_Saved_For_Later()
    {
        var cooldown = new CooldownState(maxCharges: 1);
        cooldown.Reduce(At(5), At(0));

        cooldown.Spend(At(1), rechargeSeconds: 10);

        Assert.Equal(At(11), cooldown.NextChargeAt);
    }

    [Fact]
    public void A_Reduction_Larger_Than_What_Is_Left_Makes_It_Ready_And_The_Rest_Is_Lost()
    {
        var cooldown = new CooldownState(maxCharges: 1);
        cooldown.Spend(At(0), rechargeSeconds: 10);

        cooldown.Reduce(At(5), At(8));

        Assert.Equal(1, cooldown.ChargesAt(At(8)));
        cooldown.Spend(At(8), rechargeSeconds: 10);
        Assert.Equal(At(18), cooldown.NextChargeAt);
    }

    [Fact]
    public void With_Charges_The_Rest_Of_A_Reduction_Goes_To_The_Next_Charge()
    {
        var cooldown = new CooldownState(maxCharges: 2);
        cooldown.Spend(At(0), rechargeSeconds: 12);
        cooldown.Spend(At(0), rechargeSeconds: 12);

        cooldown.Reduce(At(5), At(10));

        Assert.Equal(1, cooldown.ChargesAt(At(10)));
        Assert.Equal(At(10 + 12 - 3), cooldown.NextChargeAt);
    }

    [Fact]
    public void A_Reduction_Takes_Cooldown_Seconds_Not_Real_Seconds()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Rime" });
        hero.CooldownAccelerations.Add((_, _) => 1.0);
        var iceBlitz = hero.Abilities.OfType<IceBlitz>().Single();
        var cooldown = hero.CooldownOf(iceBlitz);
        cooldown.Spend(At(0), rechargeSeconds: 60);

        hero.ReduceCooldown(iceBlitz.Name, At(10), At(10));

        Assert.Equal(At(25), cooldown.NextChargeAt);
    }
}
