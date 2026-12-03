using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

public static class StepFights
{
    public static StepDriver Of(string hero, double haste = 0, int enemies = 1, int[]? talents = null, int seed = 1, double crit = 0,
        double spirit = 0, double mainStat = 0, double expertise = 0, int weaponAbilityId = 0, int[]? legendaries = null,
        Dictionary<GemColor, double>? gemPower = null, BuildEntry[]? glyphs = null, BuildEntry[]? augmentations = null,
        int[]? relics = null)
    {
        var build = new CharacterBuild { Name = "Test " + hero, Hero = hero, PrimaryStat = mainStat, WeaponAbilityId = weaponAbilityId };
        if (talents != null) build.Talents.AddRange(talents);
        if (legendaries != null) build.LegendaryItemIds.AddRange(legendaries);
        if (gemPower != null) build.GemPower = gemPower;
        if (glyphs != null) build.Glyphs.AddRange(glyphs);
        if (augmentations != null) build.Augmentations.AddRange(augmentations);
        if (relics is { Length: > 0 }) build.Relic1ItemId = relics[0];
        if (relics is { Length: > 1 }) build.Relic2ItemId = relics[1];
        return new StepDriver(StatPins.Import(build, haste, crit, spirit, expertise), seed, enemies);
    }

    public static BuildEntry[] Ranked(int id, int rank) => rank == 0 ? [] : [new(id, rank)];

    public static StepDriver Rime(double haste = 0, int enemies = 1, int[]? talents = null, int seed = 1, double crit = 0, double spirit = 0,
        double mainStat = 0, double expertise = 0, int weaponAbilityId = 0, int[]? legendaries = null,
        Dictionary<GemColor, double>? gemPower = null, BuildEntry[]? glyphs = null, BuildEntry[]? augmentations = null,
        int[]? relics = null) =>
        Of("Rime", haste, enemies, talents, seed, crit, spirit, mainStat, expertise, weaponAbilityId, legendaries, gemPower, glyphs,
            augmentations, relics);

    public static StepDriver Ardeos(double haste = 0, int enemies = 1, int[]? talents = null, int seed = 1, double crit = 0, double spirit = 0,
        double mainStat = 0, double expertise = 0, int weaponAbilityId = 0, int[]? legendaries = null,
        Dictionary<GemColor, double>? gemPower = null, BuildEntry[]? glyphs = null, BuildEntry[]? augmentations = null,
        int[]? relics = null) =>
        Of("Ardeos", haste, enemies, talents, seed, crit, spirit, mainStat, expertise, weaponAbilityId, legendaries, gemPower, glyphs,
            augmentations, relics);

    public static StepDriver Elarion(double haste = 0, int enemies = 1, int[]? talents = null, int seed = 1, double crit = 0, double spirit = 0,
        double mainStat = 0, double expertise = 0, int weaponAbilityId = 0, int[]? legendaries = null,
        Dictionary<GemColor, double>? gemPower = null, BuildEntry[]? glyphs = null, BuildEntry[]? augmentations = null,
        int[]? relics = null) =>
        Of("Elarion", haste, enemies, talents, seed, crit, spirit, mainStat, expertise, weaponAbilityId, legendaries, gemPower, glyphs,
            augmentations, relics);

    public static StepDriver Gunde(double haste = 0, int enemies = 1, int[]? talents = null, int seed = 1, double crit = 0, double spirit = 0,
        double mainStat = 0, double expertise = 0, int weaponAbilityId = 0, int[]? legendaries = null,
        Dictionary<GemColor, double>? gemPower = null, BuildEntry[]? glyphs = null, BuildEntry[]? augmentations = null,
        int[]? relics = null) =>
        Of("Gunde", haste, enemies, talents, seed, crit, spirit, mainStat, expertise, weaponAbilityId, legendaries, gemPower, glyphs,
            augmentations, relics);

    public static StepDriver Mara(double haste = 0, int enemies = 1, int[]? talents = null, int seed = 1, double crit = 0, double spirit = 0,
        double mainStat = 0, double expertise = 0, int weaponAbilityId = 0, int[]? legendaries = null,
        Dictionary<GemColor, double>? gemPower = null, BuildEntry[]? glyphs = null, BuildEntry[]? augmentations = null,
        int[]? relics = null) =>
        Of("Mara", haste, enemies, talents, seed, crit, spirit, mainStat, expertise, weaponAbilityId, legendaries, gemPower, glyphs,
            augmentations, relics);

    public static StepDriver Tariq(double haste = 0, int enemies = 1, int[]? talents = null, int seed = 1, double crit = 0, double spirit = 0,
        double mainStat = 0, double expertise = 0, int weaponAbilityId = 0, int[]? legendaries = null,
        Dictionary<GemColor, double>? gemPower = null, BuildEntry[]? glyphs = null, BuildEntry[]? augmentations = null,
        int[]? relics = null) =>
        Of("Tariq", haste, enemies, talents, seed, crit, spirit, mainStat, expertise, weaponAbilityId, legendaries, gemPower, glyphs,
            augmentations, relics);

    public static Core.Heroes.Rime.Rime RimeOf(this StepDriver driver) => (Core.Heroes.Rime.Rime)driver.Hero;
    public static Core.Heroes.Ardeos.Ardeos ArdeosOf(this StepDriver driver) => (Core.Heroes.Ardeos.Ardeos)driver.Hero;
    public static Core.Heroes.Elarion.Elarion ElarionOf(this StepDriver driver) => (Core.Heroes.Elarion.Elarion)driver.Hero;
    public static Core.Heroes.Gunde.Gunde GundeOf(this StepDriver driver) => (Core.Heroes.Gunde.Gunde)driver.Hero;
    public static Core.Heroes.Mara.Mara MaraOf(this StepDriver driver) => (Core.Heroes.Mara.Mara)driver.Hero;
    public static Core.Heroes.Tariq.Tariq TariqOf(this StepDriver driver) => (Core.Heroes.Tariq.Tariq)driver.Hero;
}
