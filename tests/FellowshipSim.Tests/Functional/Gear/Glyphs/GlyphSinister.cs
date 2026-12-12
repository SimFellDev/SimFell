using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;
using FellowshipSim.Core.Heroes.Rime.Talents;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

public class GlyphSinister
{
    private static StepEvent FirstHit(string hero, string ability, int rank, bool? crit)
    {
        var fight = StepFights.Of(hero, crit: 0.2, glyphs: StepFights.Ranked(TheSinister.GlyphId, rank)).WithoutDamageSpread();
        fight.FillResources();

        fight.Cast(ability, crit: crit);
        fight.Wait(3);

        return fight.Damage(ability)[0];
    }

    [Theory]
    [InlineData("Rime", "Freezing Torrent", 1, 0.01)]
    [InlineData("Rime", "Freezing Torrent", 2, 0.02)]
    [InlineData("Rime", "Freezing Torrent", 3, 0.03)]
    [InlineData("Rime", "Freezing Torrent", 4, 0.04)]
    [InlineData("Ardeos", "Fire Ball", 4, 0.04)]
    [InlineData("Elarion", "Multishot", 4, 0.04)]
    [InlineData("Gunde", "Blood Arc", 4, 0.04)]
    [InlineData("Mara", "Widow's Bite", 4, 0.04)]
    [InlineData("Tariq", "Heavy Strike", 4, 0.04)]
    public void The_Sinister_Adds_Crit_Chance_To_Core_Abilities(string hero, string core, int rank, double critChance)
    {
        var hit = FirstHit(hero, core, rank, crit: false);

        Assert.Equal(0.2 + critChance, hit.CritChance, 1e-9);
    }

    [Theory]
    [InlineData("Rime", "Freezing Torrent", 1, 0.05)]
    [InlineData("Rime", "Freezing Torrent", 2, 0.10)]
    [InlineData("Rime", "Freezing Torrent", 3, 0.15)]
    [InlineData("Rime", "Freezing Torrent", 4, 0.20)]
    [InlineData("Ardeos", "Fire Ball", 4, 0.20)]
    [InlineData("Elarion", "Multishot", 4, 0.20)]
    [InlineData("Gunde", "Blood Arc", 4, 0.20)]
    [InlineData("Mara", "Widow's Bite", 4, 0.20)]
    [InlineData("Tariq", "Heavy Strike", 4, 0.20)]
    public void The_Sinister_Adds_Crit_Power_To_Core_Abilities(string hero, string core, int rank, double critPower)
    {
        var plainCrit = FirstHit(hero, core, rank: 0, crit: true).Value;
        var sinisterCrit = FirstHit(hero, core, rank, crit: true).Value;

        AssertRatio(1 + critPower, sinisterCrit / plainCrit);
    }

    [Theory]
    [InlineData("Frost Bolt")]
    [InlineData("Ice Comet")]
    public void The_Sinister_Leaves_Other_Hits_Alone(string ability)
    {
        var plainCrit = FirstHit("Rime", ability, rank: 0, crit: true);
        var sinisterCrit = FirstHit("Rime", ability, rank: 4, crit: true);

        using var check = new Checks();
        check.Equal(plainCrit.CritChance, sinisterCrit.CritChance);
        check.Ratio(1.0, sinisterCrit.Value / plainCrit.Value);
    }

    [Theory]
    [InlineData(true, 0.24, Skip = "Per the user: whether The Sinister reaches Bursting Ice is not known")]
    [InlineData(false, 0.2)]
    public void The_Sinister_Reaches_A_Cast_Bursting_Ice_But_Not_A_Bursting_Swallows_Pulse(bool cast, double critChance)
    {
        var fight = StepFights.Of("Rime", crit: 0.2, talents: [BurstingSwallows.TalentId], glyphs: [new(TheSinister.GlyphId, 4)]);
        fight.ForceProcs(key => key == BurstingSwallows.ProcKey ? true : null);

        if (cast)
        {
            fight.Cast("Bursting Ice");
        }
        else
        {
            fight.FillResources();
            fight.Cast("Frost Bolt");
        }
        fight.Wait(3);

        var pulses = fight.Damage("Bursting Ice");

        using var check = new Checks(fight);
        check.True(pulses.Count > 0);
        foreach (var pulse in pulses) check.Equal(critChance, pulse.CritChance, what: $"pulse at {pulse.Time.TotalSeconds:F3}s");
    }

    [Theory]
    [InlineData(true, 0.24, Skip = "Per the user: whether The Sinister reaches Fire Frogs is not known")]
    [InlineData(false, 0.2)]
    public void The_Sinister_Reaches_A_Cast_Fire_Frogs_But_Not_A_Pyrophibian_Frenzy_Frog(bool cast, double critChance)
    {
        var fight = StepFights.Of("Ardeos", crit: 0.2, talents: [PyrophibianFrenzy.TalentId], glyphs: [new(TheSinister.GlyphId, 4)]);
        fight.ForceProcs(key => key == PyrophibianFrenzy.ProcKey ? !cast : null);

        fight.Cast(cast ? "Fire Frogs" : "Searing Blaze");
        fight.Wait(6);

        var attacks = fight.Ticks(FireFrogAttack.DamageEffectId);

        using var check = new Checks(fight);
        check.True(attacks.Count > 0);
        foreach (var attack in attacks) check.Equal(critChance, attack.CritChance, what: $"attack at {attack.Time.TotalSeconds:F3}s");
    }
}
