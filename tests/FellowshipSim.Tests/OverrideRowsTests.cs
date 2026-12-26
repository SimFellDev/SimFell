using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class OverrideRowsTests
{
    public static TheoryData<string> Heroes => [.. Catalog.Heroes.Keys];

    public static TheoryData<OverrideKind> KindsWithRows => [.. OverrideValues.All.Select(value => value.Kind).Distinct()];

    private static bool IsOf(TunedValue value, string hero)
    {
        var names = value.Record.Namespace!.Split('.');
        return names[2] != "Heroes" || names[3] == hero;
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void Every_Row_Of_A_Hero_And_Its_Gear_Is_A_Line_Of_One_Of_Its_Builds(string hero)
    {
        var missing = OverrideValues.All.Where(value => IsOf(value, hero) && (value.Kind != OverrideKind.Legendary || value.Record == typeof(LegendaryStats) || Catalog.GearTypes(hero).Contains(value.Record))).ToList();
        foreach (var build in OverrideBuilds.WithEveryRecord(hero))
        {
            var names = OverrideNames.Of(build);
            EngineOverride Line(TunedValue value) => new(value.Kind, AplNames.Slug(value.RecordName ?? value.Record.Name), value.Slug, value.Defaults[0]);
            var found = missing.Where(value => names.Tuned(value.Kind, AplNames.Slug(value.RecordName ?? value.Record.Name)).Contains(value)).ToList();
            var check = new OverrideCheck(build, [.. found.Select(Line)]);
            Assert.All(found, value => Assert.Null(check.Problem(Line(value))));
            missing = [.. missing.Except(found)];
        }
        Assert.Empty(missing.Select(value => $"{value.Kind} {value.Record.Name} {value.Slug}: no build of {hero} notes the record"));
    }

    [Theory]
    [MemberData(nameof(KindsWithRows))]
    public void A_Line_Of_Each_Kind_Reads_And_Changes_The_Value_It_Names(OverrideKind kind)
    {
        var line = OverrideBuilds.LineOf(kind)!;
        var text = new SimcProfile(line.Build, "").Format() + line.Text;
        Assert.Empty(SimProfile.Problems(text));
        var applied = Assert.Single(OverrideCheck.Applied(line.Build, SimProfile.Parse(text).Settings.Overrides)!);
        Assert.Equal(new AppliedOverride(line.Text.Split('=')[0], line.Record.Name, line.Value.Name, line.Value.Default, line.Value.Default), applied);
    }

    [Fact]
    public void Every_Kind_Has_Its_Word_And_Its_Title()
    {
        Assert.Equal(["ability", "hero", "talent", "aspect", "sigil", "protective_enchant", "glyph", "relic", "weapon", "legendary", "gem"], EngineOverrideLine.KindNames);
        Assert.Equal("Protective enchant", EngineOverrideLine.KindTitle(OverrideKind.ProtectiveEnchant));
        Assert.All(EngineOverrideLine.Kinds, kind => Assert.Equal(kind, EngineOverrideLine.KindOf(EngineOverrideLine.KindNames[(int)kind])));
    }

    [Fact]
    public void Every_Record_Of_The_Game_Has_A_Name_That_Finds_It()
    {
        Assert.All(OverrideRecord.All, record => Assert.True(record.IsNamed(record.Slug) && record.IsNamed(AplNames.Slug(record.Name))));
        foreach (var kind in new[] { OverrideKind.Talent, OverrideKind.Aspect, OverrideKind.Sigil, OverrideKind.ProtectiveEnchant, OverrideKind.Glyph, OverrideKind.Relic, OverrideKind.Weapon, OverrideKind.Legendary, OverrideKind.Gem })
        {
            Assert.Contains(OverrideRecord.All, record => record.Kind == kind);
        }
    }

    [Fact]
    public void Each_Example_Of_The_Docs_With_A_Row_For_Its_Record_Names_A_Value()
    {
        var lines = File.ReadAllLines(Path.Combine(TestPaths.RepositoryRoot, "docs", "SIMULATING.md"))
            .Select(line => System.Text.RegularExpressions.Regex.Match(line, "override\\.[a-z_]+\\.[a-z_]+\\.[a-z_]+=[0-9.]+").Value).Where(line => line.Length > 0).ToList();
        Assert.True(lines.Count > EngineOverrideLine.Kinds.Count);
        foreach (var entry in lines.Select(EngineOverrideLine.Parse).Where(entry => entry.Kind != OverrideKind.Ability || AbilityFields.Find(entry.Value) == null))
        {
            var rows = OverrideRecord.All.Where(record => record.Kind == entry.Kind && record.IsNamed(entry.Record)).SelectMany(record => record.Values).ToList();
            if (rows.Count > 0) Assert.Contains(rows, value => value.IsNamedBy(entry) && value.InRange(entry.Amount));
        }
    }
}
