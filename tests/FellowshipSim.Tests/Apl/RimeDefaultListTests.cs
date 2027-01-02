using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime.Talents;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Apl;

public class RimeDefaultListTests
{
    private const string HeroName = "Rime";

    private static readonly int[][] Capstones = [[], [IcyTalons.TalentId], [FrostweaversWrath.TalentId], [SoulfrostTorrent.TalentId]];

    private static readonly int[][] Legendaries =
        [[], [FrostwyrmsSpite.HeadItemId], [UndulatingSpirit.ChestItemId], [SkandisDecree.LegsItemId]];

    private static readonly BuildEntry[][] Glyphs = [[], [new(TheVehement.GlyphId)]];

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void The_Default_List_Binds_And_Casts_For_Each_Capstone_Legendary_And_The_Vehement(int enemies)
    {
        var script = AplParser.ParseScript(DefaultActionLists.Read(HeroName, DefaultActionLists.DefaultName)!);
        foreach (var capstone in Capstones)
        foreach (var legendaries in Legendaries)
        foreach (var glyphs in Glyphs)
            Assert.True(Casts(script, capstone, legendaries, glyphs, enemies), string.Join(',', [.. capstone, .. legendaries, .. glyphs.Select(glyph => glyph.Id)]));
    }

    private static bool Casts(AplActionLists script, int[] talents, int[] legendaries, BuildEntry[] glyphs, int enemies)
    {
        var hero = HeroImporter.Import(new CharacterBuild
        {
            Hero = HeroName, PrimaryStat = 1000, Talents = [.. talents], LegendaryItemIds = [.. legendaries], Glyphs = [.. glyphs],
        });
        var ctx = new SimulationContext(hero);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        for (var enemy = 0; enemy < enemies; enemy++) ctx.AddEnemy(100 + enemy, 1, "Mob", maxHealth: 1000);
        ctx.Player.CurrentTarget = ctx.AllEnemies.First();
        return script.TryAct(hero, ctx);
    }
}
