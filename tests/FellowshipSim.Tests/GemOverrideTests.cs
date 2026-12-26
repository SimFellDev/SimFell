using System.Text.Json;
using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Helena.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class GemOverrideTests
{
    private static readonly GemNode[] EveryNode =
        [.. Ruby.AllNodes, .. Amethyst.AllNodes, .. Topaz.AllNodes, .. Emerald.AllNodes, .. Sapphire.AllNodes, .. Diamond.AllNodes];

    private static StatModifier[] Conqueror(double multiplier) =>
    [
        StatModifier.More(StatType.DamageScale, multiplier),
        StatModifier.More(StatType.HealScale, multiplier),
        StatModifier.More(StatType.OutgoingAbsorptionMultiplier, multiplier),
    ];

    private static readonly Dictionary<int, AuraDef> Granted = new()
    {
        [296] = AuraDef.Effect("Might of the Minotaur", 1921, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.02)),
        [297] = AuraDef.Effect("Might of the Minotaur - II", 1922, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.06)),
        [330] = AuraDef.Effect("Essence of the Conqueror", 1951, modifiers: Conqueror(1.05)),
        [331] = AuraDef.Effect("Essence of the Conqueror - II", 1952, modifiers: Conqueror(1.15)),
        [318] = AuraDef.Effect("Adrenaline Rush", 1939, 10.0, modifiers: StatModifier.Add(StatType.Haste, 0.03)),
        [319] = AuraDef.Effect("Adrenaline Rush - II", 1940, 10.0, modifiers: StatModifier.Add(StatType.Haste, 0.09)),
        [316] = AuraDef.Effect("Essence of the Virtuoso", 1937, modifiers: StatModifier.Add(StatType.Haste, 0.02)),
        [317] = AuraDef.Effect("Essence of the Virtuoso - II", 1938, modifiers: StatModifier.Add(StatType.Haste, 0.06)),
        [322] = AuraDef.Effect("First Strike", 1943, 15.0, modifiers: StatModifier.Add(StatType.Expertise, 0.05)),
        [323] = AuraDef.Effect("First Strike - II", 1944, 15.0, modifiers: StatModifier.Add(StatType.Expertise, 0.15)),
        [294] = AuraDef.Effect("Ancestral Surge", 1919, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.08)),
        [295] = AuraDef.Effect("Ancestral Surge - II", 1920, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.24)),
        [302] = AuraDef.Effect("Tranquil Resolve", 1927, 6.0, 1, StatModifier.More(StatType.MagicalIncomingDamageMultiplier, 1.0 - 0.08)),
        [303] = AuraDef.Effect("Tranquil Resolve - II", 1928, 6.0, 1, StatModifier.More(StatType.MagicalIncomingDamageMultiplier, 1.0 - 0.24)),
    };

    private static AuraDef HarmoniousSoul(string name, int effectId, int maxStacks) => AuraDef.Effect(name, effectId, 5.0, maxStacks,
        StatModifier.Add(StatType.CritChance, 0.006), StatModifier.Add(StatType.Haste, 0.006),
        StatModifier.Add(StatType.Expertise, 0.006), StatModifier.Add(StatType.Spirit, 0.006)) with { ExpiryRemovesOneStack = true };

    private static void AssertSame(AuraDef expected, AuraDef? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Modifiers, actual.Modifiers);
        Assert.Equal(expected with { Modifiers = actual.Modifiers }, actual with { Retuned = null });
    }

    [Fact]
    public void Each_Node_Has_The_Aura_It_Had_As_A_Constant()
    {
        Assert.Equal(60, EveryNode.DistinctBy(node => node.Id).Count());
        Assert.Equal(Granted.Keys.Order(), EveryNode.Where(node => node.Grants != null).Select(node => node.Id).Order());
        foreach (var node in EveryNode.Where(node => node.Grants != null)) AssertSame(Granted[node.Id], node.Grants);
        AssertSame(HarmoniousSoul("Harmounious Soul - Small", 1959, 4), Diamond.HarmoniousSoulSmall);
        AssertSame(HarmoniousSoul("Harmounious Soul - Medium", 1960, 12), Diamond.HarmoniousSoulMedium);
    }

    [Theory]
    [InlineData(2, 0.001)]
    [InlineData(7, 0.003)]
    public void Resonating_Souls_Multiplier_Is_Bit_For_Bit_The_One_Of_Its_Shares_Of_A_Percent(int node, double perPercent)
    {
        for (var missing = 0; missing <= 100; missing++)
        {
            var steps = missing / 10;
            Assert.Equal(steps == 0 ? 1.0 : 1.0 - steps * 10 * perPercent, Sapphire.ResonatingSoulMultiplier(Sapphire.AllNodes[node], 1.0 - missing / 100.0));
        }
    }

    private static CharacterBuild Build(string hero, double power, params GemColor[] colors) => new()
    {
        Name = "x", Hero = hero, PrimaryStat = 1000, Stamina = 500, CritRating = 200, HasteRating = 200, SpiritRating = 100, Armor = 539,
        Talents = [.. Catalog.CreateHero(hero).TalentTreeSlots.Select(slot => slot.TalentId)],
        Relic1ItemId = 5926,
        GemPower = (colors.Length > 0 ? colors : Enum.GetValues<GemColor>()).ToDictionary(color => color, _ => power),
    };

    private static EngineOverride Line(string node, string value, double amount) => new(OverrideKind.Gem, node, value, amount);

    private static SimulationContext Fight(CharacterBuild build, params EngineOverride[] lines)
    {
        Assert.All(lines, line => Assert.Null(new OverrideCheck(build, lines).Problem(line)));
        var hero = HeroImporter.Import(build, EngineOverrides.Of(lines));
        var ctx = new SimulationContext(hero) { Deaths = false };
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        return ctx;
    }

    private static void Lose(SimulationContext ctx, double share) => ctx.HeroMember.Health.Lose(share * ctx.HeroMember.Health.Max, ctx);

    private static void HitWithMagic(SimulationContext ctx, EnemyTarget enemy) =>
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 1, "Attack", 1000, DamageSchool.Magic, TestFlags.NoRoll));

    private static bool Has(SimulationContext ctx, GemNode node) => ctx.Player.Auras.HasAura(node.Grants!, ctx.CurrentTime);

    [Fact]
    public void The_Docs_Example_Is_A_Line_Of_A_Hero_With_80_Ruby_Power()
    {
        var text = File.ReadAllText(Path.Combine(TestPaths.RepositoryRoot, "docs", "SIMULATING.md"));
        var line = EngineOverrideLine.Parse(System.Text.RegularExpressions.Regex.Match(text, "override\\.gem\\.[a-z_.]+=[0-9.]+").Value);
        var build = Build("Rime", 80, GemColor.Ruby);
        Assert.Null(new OverrideCheck(build, [line]).Problem(line));
        var applied = Assert.Single(OverrideCheck.Applied(build, [line])!);
        Assert.Equal(new AppliedOverride("override.gem.might_of_the_minotaur.primary_stat_increase", "Might of the Minotaur", "primary_stat_increase", 0.02, 0.05), applied);
    }

    [Fact]
    public void Each_Value_Of_Each_Node_Has_A_Row_With_Its_Number()
    {
        var rows = OverrideValues.All.Where(value => value.Kind == OverrideKind.Gem).ToList();
        Assert.Equal(112, rows.Count);
        Assert.Equal(rows.Count, rows.DistinctBy(row => $"{AplNames.Slug(row.RecordName!)}.{row.Slug}").Count());
        Assert.Equal(EveryNode.SelectMany(node => node.Values.Values), rows.Select(row => Assert.Single(row.Defaults)));
        Assert.Equal(["max_stacks"], rows.Where(row => row.IsWhole).Select(row => row.Slug).Distinct());
        Assert.Contains(rows, row => row.Slug == "heal_percent" && row.RecordName == "Reaper's Reprieve II");
    }

    [Theory]
    [InlineData(1500, "might_of_the_minotaur_ii", null)]
    [InlineData(1500, "might_of_the_minotaur", "Might of the Minotaur is not in this build")]
    [InlineData(100, "blessing_of_the_conqueror_ii", "0")]
    [InlineData(0, "might_of_the_minotaur", "Might of the Minotaur is not in this build")]
    [InlineData(1500, "sealed_fate_ii", "Sealed Fate - II is not in this build")]
    [InlineData(1500, "ruby", "there is no gem 'ruby'")]
    public void A_Node_Is_In_The_Build_Where_The_Gem_Power_Or_3_Stacks_Of_Residue_Activate_It(double power, string node, string? problem)
    {
        var line = Line(node, node.StartsWith("blessing", StringComparison.Ordinal) ? "damage_increase" : node.StartsWith("sealed", StringComparison.Ordinal) ? "crit_chance_bonus" : "primary_stat_increase", 0.1);
        var found = new OverrideCheck(Build("Rime", power, GemColor.Ruby), [line]).Problem(line)?.Text;
        Assert.Equal(problem == "0" ? null : problem, found);
    }

    [Fact]
    public void A_Hero_With_No_Gem_Override_Has_The_Tables_Of_The_Game()
    {
        IReadOnlyList<GemNode> TreeOf(params EngineOverride[] lines) => HeroImporter.Import(Build("Rime", 1500, GemColor.Ruby), EngineOverrides.Of(lines)).Gems[0].Tree;
        Assert.Same(Ruby.AllNodes, TreeOf());
        Assert.Same(Ruby.AllNodes, TreeOf(new EngineOverride(OverrideKind.Ability, "frost_bolt", "resource_gain", 4)));
        Assert.NotSame(Ruby.AllNodes, TreeOf(Line("titans_blood_ii", "stamina_increase", 0.1)));
    }

    [Fact]
    public void Might_Of_The_Minotaurs_Primary_Stat_Changes_Its_Value_And_Its_Aura_Together()
    {
        var plain = Fight(Build("Rime", 80, GemColor.Ruby)).Player;
        var changed = Fight(Build("Rime", 80, GemColor.Ruby), Line("might_of_the_minotaur", "primary_stat_increase", 0.05)).Player;
        var node = changed.Gems[0].NodeInSlot(Ruby.MightOfTheMinotaurSlot)!;
        Assert.Equal(0.05, node.Value(GemValue.PrimaryStatIncrease));
        Assert.Equal(1.05, Assert.Single(node.Grants!.Modifiers).Value);
        Assert.Equal(1.05 / 1.02, changed.PrimaryAttribute(SimTime.Zero) / plain.PrimaryAttribute(SimTime.Zero), 9);
        Assert.Equal(0.02, Ruby.AllNodes[0].Value(GemValue.PrimaryStatIncrease));
    }

    [Fact]
    public void Residue_Keeps_The_Overridden_Numbers()
    {
        var ctx = Fight(Build("Rime", 80, GemColor.Ruby), Line("might_of_the_minotaur_ii", "primary_stat_increase", 0.5), Line("might_of_the_minotaur", "primary_stat_increase", 0.1));
        var hero = ctx.Player;
        double Might() => hero.Auras.Fold(StatType.PrimaryAttributeMultiplier, 1.0, ctx.CurrentTime);
        var without = Might() / 1.1;
        AnomalousOrbs.SetResidue(hero, GemColor.Ruby, 2, ctx.CurrentTime);
        Assert.Equal(1.5, Might() / without, 9);
        AnomalousOrbs.SetResidue(hero, GemColor.Ruby, 0, ctx.CurrentTime);
        Assert.Equal(1.1, Might() / without, 9);
    }

    [Fact]
    public void Essence_Of_The_Conqueror_Of_A_Node_Residue_Activates_Is_Not_Up_Before_The_Next_Boss()
    {
        var ctx = Fight(Build("Rime", 80, GemColor.Ruby));
        AnomalousOrbs.SetResidue(ctx.Player, GemColor.Ruby, 1, ctx.CurrentTime);
        Assert.NotNull(ctx.Player.Gems[0].NodeInSlot(Ruby.BlessingOfTheConquerorSlot));
        Assert.False(Has(ctx, Ruby.AllNodes[4]));
        Assert.Contains(Ruby.AllNodes[4].Grants!, ctx.Player.BossAuras);
    }

    [Fact]
    public void Residue_Of_A_Colour_Without_Power_Has_The_Overridden_Numbers()
    {
        var hero = HeroImporter.Import(Build("Rime", 1500, GemColor.Ruby), EngineOverrides.Of([Line("feline_grace", "haste_bonus", 0.5)]));
        var ctx = new SimulationContext(hero);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        AnomalousOrbs.SetResidue(hero, GemColor.Topaz, 1, ctx.CurrentTime);
        Assert.Equal(0.5, hero.Gems.First(gem => gem.Color == GemColor.Topaz).NodeInSlot(Topaz.FelineGraceSlot)!.Value(GemValue.HasteBonus));
    }

    [Theory]
    [InlineData(1.0, false, false)]
    [InlineData(0.5, true, true)]
    public void Might_Of_The_Minotaur_Is_Up_Above_The_Overridden_Health(double threshold, bool isUpAtFullHealth, bool isUpAt70Percent)
    {
        var ctx = Fight(Build("Rime", 600, GemColor.Ruby), Line("might_of_the_minotaur_ii", "health_threshold", threshold));
        Assert.Equal(isUpAtFullHealth, Has(ctx, Ruby.AllNodes[5]));
        Lose(ctx, 0.3);
        Assert.Equal(isUpAt70Percent, Has(ctx, Ruby.AllNodes[5]));
        Lose(ctx, 0.3);
        Assert.False(Has(ctx, Ruby.AllNodes[5]));
    }

    [Theory]
    [InlineData(1.0, false)]
    [InlineData(0.5, true)]
    public void Residue_To_A_Rank_With_Another_Health_Threshold_Reads_The_Health_At_Once(double threshold, bool isUp)
    {
        var ctx = Fight(Build("Rime", 80, GemColor.Ruby), Line("might_of_the_minotaur_ii", "health_threshold", threshold));
        if (threshold < 1.0) Lose(ctx, 0.3);
        Assert.Equal(threshold >= 1.0, Has(ctx, Ruby.AllNodes[0]));
        AnomalousOrbs.SetResidue(ctx.Player, GemColor.Ruby, 2, ctx.CurrentTime);
        Assert.Equal(isUp, Has(ctx, Ruby.AllNodes[5]));
        Assert.False(Has(ctx, Ruby.AllNodes[0]));
    }

    [Fact]
    public void Unyielding_Vitality_Heals_At_The_Overridden_Period_Of_Each_Rank()
    {
        var ctx = Fight(Build("Rime", 220, GemColor.Ruby), Line("unyielding_vitality", "seconds", 5), Line("unyielding_vitality_ii", "seconds", 1));
        var healed = new List<double>();
        ctx.Player.OnHealingDone += (_, _, _, at) => healed.Add(at.CurrentTime.TotalSeconds);
        Lose(ctx, 0.5);
        ctx.RunUntil(SimTime.FromSeconds(10.5));
        Assert.Equal([5, 10], healed);
        AnomalousOrbs.SetResidue(ctx.Player, GemColor.Ruby, 2, ctx.CurrentTime);
        ctx.RunUntil(SimTime.FromSeconds(17.5));
        Assert.Equal([5, 10, 15, 16, 17], healed);
    }

    [Fact]
    public void Reapers_Reprieve_Heals_At_The_Overridden_Period_For_The_Overridden_Time()
    {
        var ctx = Fight(Build("Rime", 220, GemColor.Amethyst), Line("reapers_reprieve", "seconds", 3), Line("reapers_reprieve", "duration", 9), Line("reapers_reprieve", "heal_percent", 0.3));
        Lose(ctx, 0.9);
        var healed = new List<double>();
        ctx.Player.OnHealingDone += (done, _, _, _) => healed.Add(done.Amount / ctx.HeroMember.Health.Max);
        ctx.RemoveEnemy(ctx.AddEnemy(1, 1, "Enemy"), defeated: true);
        ctx.RunUntil(SimTime.FromSeconds(30));
        Assert.Equal(3, healed.Count);
        Assert.All(healed, share => Assert.Equal(0.1, share, 9));
    }

    [Fact]
    public void Rogues_Resurgence_Is_Ready_After_The_Overridden_Cooldown()
    {
        var ctx = Fight(Build("Rime", 220, GemColor.Topaz), Line("rogues_resurgence", "cooldown", 5));
        var heals = 0;
        ctx.Player.OnHealingDone += (_, _, _, _) => heals++;
        Lose(ctx, 0.7);
        ctx.RunUntil(SimTime.FromSeconds(4));
        Lose(ctx, 0.01);
        Assert.Equal(1, heals);
        ctx.RunUntil(SimTime.FromSeconds(6));
        Lose(ctx, 0.01);
        Assert.Equal(2, heals);
    }

    [Fact]
    public void Sentinels_Bastion_Has_The_Overridden_Period_Duration_And_Consumption()
    {
        var ctx = Fight(Build("Rime", 220, GemColor.Emerald), Line("sentinels_bastion", "cooldown", 20), Line("sentinels_bastion", "shield_duration", 5), Line("sentinels_bastion", "consumption_scaler", 0.25));
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        var applied = new List<double>();
        ctx.Player.OnAbsorbApplied += (absorb, _, at) =>
        {
            Assert.Equal(0.25, absorb.ConsumptionScaler);
            applied.Add(at.CurrentTime.TotalSeconds);
        };
        ctx.RunUntil(SimTime.FromSeconds(7));
        HitWithMagic(ctx, enemy);
        ctx.RunUntil(SimTime.FromSeconds(41));
        Assert.Equal([20, 40], applied);
        ctx.RunUntil(SimTime.FromSeconds(46));
        Assert.Equal(0, ctx.HeroMember.AbsorbAmount(ctx.CurrentTime));
    }

    [Theory]
    [InlineData(null, null, 0.85)]
    [InlineData(0.25, null, 0.94)]
    [InlineData(null, 0.1, 0.5)]
    [InlineData(null, 1.0, 0.0)]
    [InlineData(0.0, null, 1.0)]
    public void Resonating_Soul_At_Half_Health_Has_The_Overridden_Interval_And_Reduction(double? interval, double? reduction, double multiplier)
    {
        var lines = new List<EngineOverride>();
        if (interval is { } each) lines.Add(Line("resonating_soul_ii", "health_interval", each));
        if (reduction is { } share) lines.Add(Line("resonating_soul_ii", "damage_reduction", share));
        var ctx = Fight(Build("Rime", 1000, GemColor.Sapphire), [.. lines]);
        var before = ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier);
        Lose(ctx, 0.5);
        Assert.Equal(multiplier, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier) / before, 9);
    }

    [Fact]
    public void Tranquil_Resolve_Has_The_Overridden_Reduction_Duration_And_Cooldown()
    {
        var ctx = Fight(Build("Rime", 220, GemColor.Diamond), Line("tranquil_resolve", "damage_reduction", 0.5), Line("tranquil_resolve", "duration", 2), Line("tranquil_resolve", "cooldown", 4));
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        double Taken() => ctx.MemberStat(ctx.HeroMember, StatType.MagicalIncomingDamageMultiplier);
        HitWithMagic(ctx, enemy);
        Assert.Equal(0.5, Taken(), 9);
        ctx.RunUntil(SimTime.FromSeconds(3));
        HitWithMagic(ctx, enemy);
        Assert.Equal(1.0, Taken(), 9);
        ctx.RunUntil(SimTime.FromSeconds(5));
        HitWithMagic(ctx, enemy);
        Assert.Equal(0.5, Taken(), 9);
    }

    [Theory]
    [InlineData(2, 5.0, 2)]
    [InlineData(0, 5.0, 0)]
    [InlineData(4, 0.0, 0)]
    public void Harmonious_Soul_Has_The_Overridden_Stacks_And_Duration(int most, double seconds, int stacks)
    {
        var ctx = Fight(Build("Rime", 80, GemColor.Diamond), Line("harmonious_soul", "max_stacks", most), Line("harmonious_soul", "duration", seconds));
        ctx.RunUntil(SimTime.FromSeconds(1));
        for (var i = 0; i < 6; i++) ctx.RemoveEnemy(ctx.AddEnemy(1, 1, "Enemy"), defeated: true);
        Assert.Equal(stacks, ctx.Player.Auras.GetStacks(Diamond.HarmoniousSoulSmall, ctx.CurrentTime));
    }

    [Theory]
    [InlineData(null, 539)]
    [InlineData(100.0, 599)]
    [InlineData(0.0, 499)]
    public void Stoics_Teachings_40_Armor_In_The_Builds_Armor_Becomes_The_Overridden_One(double? bonus, double armor)
    {
        var ctx = Fight(Build("Helena", 150, GemColor.Diamond), bonus is { } amount ? [Line("stoics_teachings", "armor_bonus", amount)] : []);
        Assert.Equal(armor, ctx.Player.Stats.Armor);
        var perStack = GleamingShield.Constants.AdditionalArmorPerStack * 499;
        Assert.Equal(perStack, Assert.Single(ctx.Player.Talents.OfType<GleamingShield>()).Buff.Modifiers[0].Value, 9);
        AnomalousOrbs.SetResidue(ctx.Player, GemColor.Diamond, 2, ctx.CurrentTime);
        Assert.Equal(619, ctx.MemberStat(ctx.HeroMember, StatType.Armor), 9);
    }

    private static string Sim(CharacterBuild build, DungeonProfile? dungeon, params EngineOverride[] overrides)
    {
        var slugs = HeroImporter.Import(build).Abilities.OrderByDescending(ability => ability.Category is AbilityCategory.Spirit or AbilityCategory.Relic)
            .ThenByDescending(ability => ability.BaseCooldownSeconds).Select(ability => AplNames.Slug(ability.Name)).Distinct();
        var actions = AplParser.ParseScript(string.Join('\n', slugs.Select((slug, at) => $"actions{(at == 0 ? "" : "+")}=/{slug}")));
        var fight = new SimSettings(1, 30, StartingSpirit: 100, Dungeon: dungeon).FightFor(new SimcProfile(build, ""));
        var result = new MonteCarloSimulator(() => HeroImporter.Import(build, EngineOverrides.Of(overrides)), actions)
            .Run(SimTime.FromSeconds(30), 1, degreeOfParallelism: 1, fight: fight);
        return JsonSerializer.Serialize(SimResult.From(result), JsonSerializerOptions.Web);
    }

    [Theory]
    [InlineData(OverrideBuilds.RankOnePower)]
    [InlineData(OverrideBuilds.RankTwoPower)]
    public void Each_Row_Changes_A_Dungeon_At_A_Tenth_Of_Its_Number_And_Sims_At_1_5_Times_It(double power)
    {
        var build = Build("Helena", power);
        var active = HeroImporter.Import(build).Gems.SelectMany(gem => gem.Nodes).ToHashSet();
        var plain = Sim(build, DefaultDungeons.Default);
        Assert.Equal(plain, Sim(build, DefaultDungeons.Default));
        var rows = OverrideValues.All.Where(value => value.Node is { } node && active.Contains(node)).ToList();
        Assert.Equal(56, rows.Count);
        foreach (var row in rows)
        {
            EngineOverride At(double times) => Line(AplNames.Slug(row.RecordName!), row.Slug, row.IsWhole ? Math.Ceiling(row.Defaults[0] * times) : row.Defaults[0] * times);
            Assert.True(Sim(build, DefaultDungeons.Default, At(0.1)) != plain, $"{EngineOverrideLine.Format(At(0.1))} changes no result");
            Sim(build, null, At(1.5));
        }
    }
}
