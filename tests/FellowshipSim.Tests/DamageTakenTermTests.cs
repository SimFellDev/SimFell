using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// The damage taken terms common to several heroes: the auras of the environment, of enemies and of other players on the
/// followed hero that a replay applies from the log (<see cref="PartyBuffs"/>). Each test deals one hit with and without the
/// aura and checks the share.
/// </summary>
public class DamageTakenTermTests
{
    /// <summary>Damage after mitigation of one magic hit of 1000 on a fresh Helena, with <paramref name="aura"/> up when given.</summary>
    private static double Hit(AuraDef? aura, DamageSchool school = DamageSchool.Magic)
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Helena", PrimaryStat = 200, Stamina = 500 });
        var ctx = new SimulationContext(hero);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        if (aura != null) hero.Auras.Apply(aura with { Duration = SimTime.Infinite }, ctx.CurrentTime);
        var taken = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 1, "Hit", 1000, school, EffectCalculationFlags.None, false));
        return taken.Unmitigated - taken.Mitigated;
    }

    /// <summary>
    /// Storm Shield (1002700) halves every hit on the player: effect 2698's IncomingDamageMultiplier 0.5. Logs: Helena's
    /// hits under it in her 18 fights (2,386) and Meiko's in her 16 (1,205).
    /// </summary>
    [Fact]
    public void Storm_Shield_Halves_A_Hit()
    {
        var buff = PartyBuffs.Find(1002700);
        Assert.NotNull(buff);
        Assert.Equal(0.5, StormShield.Constants.ShieldBuffIncomingDamageMultiplier);
        Assert.Equal(0.5, Hit(buff!.Aura) / Hit(null), 6);
        Assert.Equal(0.5, Hit(buff.Aura, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
    }

    /// <summary>
    /// The White Witch's Boon: Shield (1002492) halves every hit on the player: its linked effect 2491's
    /// IncomingDamageMultiplier 0.5. Logs: 7Zmfx9gq6HjvThzc fight 1, Spiritual Surge on Meiko at 563,818 ms, 29,872 against
    /// the engine's 59,744 without the term.
    /// </summary>
    [Fact]
    public void The_White_Witchs_Boon_Shield_Halves_A_Hit()
    {
        var buff = PartyBuffs.Find(1002492);
        Assert.NotNull(buff);
        Assert.Equal(0.5, EiraTheWhiteWitch.WinterRuneShieldIncomingDamageMultiplier);
        Assert.Equal(60, buff!.Aura.Duration.TotalSeconds, 6);
        Assert.Equal(0.5, Hit(buff.Aura) / Hit(null), 6);
    }
}
