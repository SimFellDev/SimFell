using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Expressions;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class RimeGearTests
{
    private readonly record struct DamageHit(double Time, double Amount, bool Crit);

    private readonly record struct BoltStacks(double Time, int Stacks);

    [Fact]
    public void Skandis_Decree_Makes_Bursting_Ice_Pulse_For_Two_Seconds_More()
    {
        const string apl = "actions=bursting_ice\nactions+=/frost_bolt";
        var without = Hits(new CharacterBuild { Hero = "Rime", PrimaryStat = 1000 }, apl, h => h.GetAbility<BurstingIce>()!.DamageLogId);
        var build = new CharacterBuild { Hero = "Rime", PrimaryStat = 1000, LegendaryItemIds = [SkandisDecree.LegsItemId] };
        Assert.Equal(2, HeroImporter.Import(build).GetAbility<BurstingIce>()!.BonusDurationSeconds);

        var with = Hits(build, apl, h => h.GetAbility<BurstingIce>()!.DamageLogId);
        Assert.InRange((double)with / without, 1.5, 1.8);
    }

    [Fact]
    public void Natures_Fury_Bounces_Four_Times()
    {
        var build = new CharacterBuild { Hero = "Rime", PrimaryStat = 1000, WeaponAbilityId = NaturesFury.AbilityId };
        var hero = HeroImporter.Import(build);
        Assert.IsType<NaturesFury>(hero.WeaponAbility);

        var hits = new List<DamageHit>();
        hero.OnDamageDealt += (in dmg) => { if (dmg.AbilityId == NaturesFury.AbilityId) hits.Add(new DamageHit(dmg.Timestamp.TotalSeconds, dmg.Amount, dmg.IsCrit)); };
        new MonteCarloSimulator(() => hero, AplParser.ParseScript("actions=natures_fury\nactions+=/frost_bolt"))
            .Run(SimTime.FromSeconds(30), 1, NaturesFury.Hits, degreeOfParallelism: 1);

        Assert.Equal(NaturesFury.Hits, hits.Count);
        for (var i = 1; i < hits.Count; i++) Assert.Equal(NaturesFury.BounceSeconds, hits[i].Time - hits[i - 1].Time, 3);
    }

    [Fact]
    public void Voidbringers_Touch_Is_A_Debuff_On_Its_Target_Until_It_Erupts()
    {
        var vocabulary = AplVocabulary.For("Rime");
        var touched = AplParser.ParseExpression("debuff.voidbringers_touch.up");
        Assert.Equal(AplTokenKind.Debuff, vocabulary.Classify((PropertyExpression)touched).Kind);

        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Rime", PrimaryStat = 1000, WeaponAbilityId = VoidbringersTouch.AbilityId });
        var frostBolt = hero.GetAbility<FrostBolt>()!.DamageLogId;
        var bolts = new List<BoltStacks>();
        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.AbilityId == frostBolt) bolts.Add(new BoltStacks(dmg.Timestamp.TotalSeconds, dmg.Target!.Auras.GetStacks(VoidbringersTouch.Debuff, dmg.Timestamp)));
        };
        new MonteCarloSimulator(() => hero, AplParser.ParseScript("actions=voidbringers_touch,if=!debuff.voidbringers_touch.up\nactions+=/frost_bolt"))
            .Run(SimTime.FromSeconds(40), 1, 1, degreeOfParallelism: 1);

        Assert.Contains(bolts, b => b.Time < 15);
        Assert.Contains(bolts, b => b.Time > 15);
        Assert.All(bolts, b => Assert.Equal(b.Time < 15 ? 1 : 0, b.Stacks));
    }

    private static int Hits(CharacterBuild build, string apl, Func<Hero, int> damageId)
    {
        var hero = HeroImporter.Import(build);
        var id = damageId(hero);
        var hits = 0;
        hero.OnDamageDealt += (in dmg) => { if (dmg.AbilityId == id) hits++; };
        new MonteCarloSimulator(() => hero, AplParser.ParseScript(apl)).Run(SimTime.FromSeconds(120), 1, 1, degreeOfParallelism: 1);
        return hits;
    }
}
