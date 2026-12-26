using FellowshipSim.Engine.Simc;
using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Editing;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.LanguageServer;

namespace FellowshipSim.Tests.Simc;

public class SimcLanguageServerTests
{
    private const string Profile = """
        rime="sww"
        primary_stat=161
        talents=avalanche/coalescing_frost
        # the list
        actions+=/frost_bolt,if=buff.
        actions+=/not_an_ability
        """;

    private static readonly SimcLanguage Language = new();

    [Fact]
    public void An_Action_List_Has_The_Hero_Of_Its_Folder()
    {
        var path = Path.Combine("src", "FellowshipSim.Core", "Heroes", "Gunde", "ActionLists", "Default.simc");
        Assert.Equal("Gunde", SimcFile.Of(Path.GetFullPath(path), "actions+=/x").Hero);
    }

    [Fact]
    public void A_File_With_No_Hero_Has_No_Action_List_Check()
    {
        Assert.Null(SimcFile.Of(null, "actions+=/x").Hero);
        var check = Language.Check(null, "actions+=/x")!;
        Assert.Empty(check.ActionLists);
        Assert.Empty(check.Tokens);
        Assert.Empty(check.Problems);
    }

    [Fact]
    public void The_Hero_Line_Can_Follow_Settings_And_A_Dungeon()
    {
        Assert.Equal("Rime", SimcFile.Of(null, "iterations=100\ndungeon=Default\nrime=\"x\"\nactions+=/frost_bolt").Hero);
    }

    [Fact]
    public void A_Bare_Action_With_No_Hero_Line_Is_An_Action_Line()
    {
        var path = Path.GetFullPath(Path.Combine("src", "Heroes", "Rime", "ActionLists", "Default.simc"));
        var file = SimcFile.Of(path, "frost_bolt,if=buff.chill.up");
        Assert.Empty(file.ProfileLines);
        Assert.Contains("frost_bolt", file.ActionList);
    }

    public static TheoryData<string> ShippedFiles()
    {
        var files = new TheoryData<string>();
        files.Add(Path.Combine(TestPaths.RepositoryRoot, "benchmarks", "FellowshipSim.Benchmarks", "Fixtures", "rime.simc"));
        return files;
    }

    [Theory]
    [MemberData(nameof(ShippedFiles))]
    public void A_Shipped_File_Has_No_Error(string path)
    {
        var text = File.ReadAllText(path);
        var errors = SimcLanguageServer.Diagnostics(text, Language.Check(path, text)).Where(d => (int)d!["severity"]! == 1).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors.Select(d => (string)d!["message"]!)));
    }

    [Fact]
    public void A_Formatted_Sim_Profile_Has_No_Problem()
    {
        var build = new CharacterBuild { Hero = "Rime", Name = "x" };
        var settings = new SimSettings(100, 300, 1, Dungeon: DefaultDungeons.Default);
        Assert.Empty(SimProfile.Problems(new SimProfile(new SimcProfile(build, ""), settings).Format()));
    }

    [Theory]
    [InlineData("rime=\"x\"\nnot_a_key=1", 2, "unknown key 'not_a_key'")]
    [InlineData("rime=\"x\"\ntalents=not_a_talent", 2, "no talent 'not_a_talent'")]
    [InlineData("rime=\"x\"\nprimary_stat=many", 2, "'many' is not a number")]
    [InlineData("iterations=0", 1, "'0' is not a whole number of at least 1")]
    [InlineData("boss=maybe", 1, "'maybe' is not true or false")]
    [InlineData("primary_stat=1", 1, SimcProfile.NoHeroProblem)]
    public void A_Bad_Line_Has_Its_Problem(string text, int line, string problem)
    {
        Assert.Contains(new SimProfileProblem(line, problem), SimProfile.Problems(text));
    }

    [Fact]
    public void Each_Bad_Line_Has_Its_Own_Problem()
    {
        var problems = SimProfile.Problems("rime=\"x\"\nnot_a_key=1\nprimary_stat=many\nseed=x\ndungeon=D\npull.1=/duration=x");
        Assert.Equal([2, 3, 6, 4], problems.Select(p => p.Line));
    }

    [Fact]
    public void A_Dungeon_Alone_Reads_And_Its_Problems_Are_On_Its_Lines()
    {
        var dungeon = DefaultDungeons.Read(DefaultDungeons.DefaultName)!;
        Assert.Empty(Language.Check(null, dungeon)!.Problems);

        const string text = "dungeon=D\npull.1=/duration=10,pull_with=2\npull.1+=/count=1,name=Imp,hit_points=1,spirit_points=1";
        var diagnostic = SimcLanguageServer.Diagnostics(text, Language.Check(null, text)).Single()!;
        Assert.Contains("no pull 2", (string)diagnostic["message"]!);
        Assert.Equal(1, (int)diagnostic["range"]!["start"]!["line"]!);
    }

    [Fact]
    public void A_Problem_Is_On_The_Name_It_Quotes()
    {
        const string text = "rime=\"x\"\ntalents=avalanche/not_a_talent";
        var range = SimcLanguageServer.Diagnostics(text, Language.Check(null, text)).Last()!["range"]!;
        Assert.Equal("talents=avalanche/".Length, (int)range["start"]!["character"]!);
        Assert.Equal("talents=avalanche/not_a_talent".Length, (int)range["end"]!["character"]!);
    }

    [Fact]
    public void Profile_Lines_Have_Tokens()
    {
        const string text = "# a dungeon\ndungeon=\"Cithrel's Fall\"\npull.1=/count=4,name=Imp,after_deaths=50%\nboss=true";
        var tokens = Language.Check(null, text)!.Tokens;
        string[] words(AplTokenKind kind) => tokens.Where(t => t.Kind == kind).Select(t => text.Substring(t.Start, t.Length)).ToArray();
        Assert.Equal(["# a dungeon"], words(AplTokenKind.Comment));
        Assert.Equal(["pull.1"], words(AplTokenKind.List));
        Assert.Equal(["dungeon", "count", "name", "after_deaths", "boss", "true"], words(AplTokenKind.Keyword));
        Assert.Equal(["4", "50"], words(AplTokenKind.Number));
        Assert.Equal(["\"Cithrel's Fall\"", "Imp"], words(AplTokenKind.Named));
    }

    [Fact]
    public void A_Party_Member_Line_Has_Tokens_And_A_Bad_Role_Has_Its_Diagnostic()
    {
        const string text = "rime=\"x\"\nparty_member=Gwen,role=tank,stamina=900\nparty_member=Sam,role=wizard\nparty_member=Ada";
        var check = Language.Check(null, text)!;
        string[] words(AplTokenKind kind) => check.Tokens.Where(t => t.Kind == kind).Select(t => text.Substring(t.Start, t.Length)).ToArray();

        Assert.Equal(["party_member", "role", "stamina", "party_member", "role", "party_member"], words(AplTokenKind.Keyword).Skip(0).Where(w => w != "true").ToArray());
        Assert.Equal(["Gwen", "tank", "Sam", "wizard", "Ada"], words(AplTokenKind.Named).Where(w => w != "\"x\"").ToArray());
        Assert.Equal(["900"], words(AplTokenKind.Number));
        Assert.Contains(new SimProfileProblem(3, "'wizard' is not a role (tank, healer, dps)"), check.Problems);
        var diagnostic = SimcLanguageServer.Diagnostics(text, check).Single()!;
        Assert.Equal(2, (int)diagnostic["range"]!["start"]!["line"]!);
        Assert.Contains("'wizard' is not a role", (string)diagnostic["message"]!);
    }

    [Fact]
    public void A_Party_Member_Line_Has_Its_Keys_And_Their_Values()
    {
        Assert.Contains("party_member", Items(Hero + "party_member=A\npart|"));
        Assert.Empty(Items(Hero + "party_member=|"));
        Assert.Empty(Items(Hero + "party_member=A,|"));
        Assert.Equal([.. PartyMemberLine.Keys.Where(k => k != "role"), "party_member"],
            Items(Hero + "party_member=A\nrole=tank\n|").Where(i => PartyMemberLine.Keys.Contains(i) || i == "party_member"));
        Assert.DoesNotContain("talents", Items(Hero + "party_member=A\n|"));
        Assert.Equal("role", Items(Hero + "party_member=A\nro|").First());
        Assert.Equal(["stamina"], Items(Hero + "party_member=A\nstam|"));
        Assert.Contains("role", Items(Hero + "party_member=A\nrole=tank\nparty_member=B\n|"));
        Assert.Equal(["tank", "healer", "dps"], Items(Hero + "party_member=A\nrole=|"));
        Assert.Equal(GameHeroData.Heroes.Select(h => h.Name).Order(), Items(Hero + "party_member=A\nhero=|").Order());
        Assert.Equal(["Helena"], Items(Hero + "party_member=A\nhero=Hel|"));
        Assert.Empty(Items(Hero + "party_member=A\nstamina=|"));
        Assert.Equal("party_member=", Pick("rime=\"x\"\nparty_m|", "party_member").Written);
    }

    [Fact]
    public void An_Incoming_Hit_Line_Has_Its_Keys_And_Their_Values()
    {
        Assert.Contains("incoming_hit", Items(Hero + "incoming_|"));
        Assert.Equal(["none"], Items(Hero + "incoming_hit=|"));
        Assert.Equal(IncomingHitLine.Keys, Items(Hero + "incoming_hit=a,|"));
        Assert.DoesNotContain("target", Items(Hero + "incoming_hit=a,target=tank,|"));
        Assert.Equal(["tank", "all", "random", "not_tank"], Items(Hero + "incoming_hit=a,target=|"));
        Assert.Equal(["physical", "magic"], Items(Hero + "incoming_hit=a,school=|"));
        Assert.Equal(["any", "boss", "trash"], Items(Hero + "incoming_hit=a,phase=|"));
        Assert.Contains("EnemyMagicalArea", Items(Hero + "incoming_hit=a,preset=EnemyMag|"));
        Assert.Empty(Items(Hero + "incoming_hit=a,amount=|"));
    }

    [Fact]
    public void A_Source_Link_Is_One_Token()
    {
        const string text = "rime=\"x\"\nsource=https://example.com/a?b=1";
        var token = Language.Check(null, text)!.Tokens[^1];
        Assert.Equal("https://example.com/a?b=1", text.Substring(token.Start, token.Length));
    }

    private static IEnumerable<string> Items(string text, bool always = true)
    {
        var at = text.IndexOf('|');
        var list = Language.Complete(null, text.Remove(at, 1), at, always);
        return list?.Items.Select(i => i.Text) ?? [];
    }

    private static Completion Pick(string text, string item)
    {
        var at = text.IndexOf('|');
        return Language.Complete(null, text.Remove(at, 1), at, true)!.Items.Single(i => i.Text == item);
    }

    private const string Hero = "rime=\"x\"\n";

    [Fact]
    public void A_Line_Start_Lists_The_Keys_The_File_Does_Not_Have()
    {
        var keys = Items(Hero + "primary_stat=1\niterations=1\n|").ToList();
        Assert.DoesNotContain("primary_stat", keys);
        Assert.DoesNotContain("iterations", keys);
        Assert.DoesNotContain("frost_bolt", keys);
        Assert.Contains("actions", keys);
        Assert.Contains("dungeon", Items(Hero + "dun|"));
        Assert.Contains("pull", Items(Hero + "pu|"));
        Assert.Contains(SimProfile.Seed, Items(Hero + "se|"));
        Assert.Contains(SimProfile.IncomingDamage, Items(Hero + "inc|"));
        Assert.Equal(["true", "false"], Items(Hero + "incoming_damage=|"));
        Assert.Contains("talents", Items(Hero + "tal|"));
        Assert.Equal("talents=", Pick(Hero + "tal|", "talents").Written);
        Assert.True(Pick(Hero + "tal|", "talents").OpensNext);
    }

    [Fact]
    public void The_Affixes_Key_Lists_The_Affixes_Without_Those_Listed()
    {
        Assert.Contains("affixes", Items(Hero + "aff|"));
        var all = FellowshipSim.Core.Dungeons.Affixes.DungeonAffix.All.Select(a => a.Key).ToList();
        Assert.Equal(all, Items(Hero + "affixes=|"));
        Assert.Equal(all.Where(k => k != "anomalous_orbs"), Items(Hero + "affixes=anomalous_orbs,|"));
        Assert.Contains("anomalous_orbs", Items(Hero + "affixes=anom|"));
    }

    [Fact]
    public void A_File_With_No_Hero_Line_Lists_The_Heroes()
    {
        Assert.Contains("rime", Items("ri|"));
        Assert.Equal("rime=\"", Pick("ri|", "rime").Written);
    }

    [Fact]
    public void Lists_Have_Their_Names_Without_Those_Listed()
    {
        var talents = Items(Hero + "talents=|").ToList();
        Assert.Contains("avalanche", talents);
        Assert.DoesNotContain("avalanche", Items(Hero + "talents=avalanche/|"));
        Assert.Contains("sapphire", Items(Hero + "gems=sapph|"));
        Assert.Equal("sapphire:", Pick(Hero + "gems=sapph|", "sapphire").Written);
        Assert.Empty(Items(Hero + "gems=sapphire:|"));
        Assert.NotEmpty(Items(Hero + "gem_sockets=|"));
        Assert.NotEmpty(Items(Hero + "stat_enchants=|"));
    }

    [Theory]
    [InlineData("head")]
    [InlineData("weapon")]
    [InlineData("relic1")]
    [InlineData("legendary")]
    [InlineData("bag")]
    public void A_Gear_Line_Picks_An_Item_That_Reads(string key)
    {
        var text = $"{Hero}{key}=|";
        var item = Language.Complete(null, text.Remove(text.IndexOf('|'), 1), text.Length - 1, true)!.Items[0];
        Assert.Empty(SimProfile.Problems($"{Hero}{key}={item.Written}"));
    }

    [Fact]
    public void A_Gear_Line_Has_Its_Options_After_A_Comma()
    {
        Assert.Equal(["id", "tempers"], Items(Hero + "ring1=x,|"));
    }

    [Fact]
    public void A_Bag_Line_Has_The_Heros_Items_And_Its_Options_And_Its_Key_Repeats()
    {
        Assert.Contains("bag", Items(Hero + "bag=bonebleached_headwrap,id=5885,tempers=8\nba|"));
        Assert.Equal("bonebleached_headwrap,id=5885,tempers=0", Pick(Hero + "bag=bonebl|", "bonebleached_headwrap").Written);
        Assert.Contains("ashas_chronoshift_spire", Items(Hero + "bag=ashas|"));
        Assert.Equal(["id", "tempers"], Items(Hero + "bag=x,|"));
    }

    [Fact]
    public void A_Setting_Has_Its_Values()
    {
        Assert.Equal(["true", "false"], Items("boss=|"));
        Assert.Empty(Items("iterations=|"));
        Assert.Empty(Items(Hero + "primary_stat=|"));
    }

    [Fact]
    public void A_Pull_Line_Has_Its_Options_And_The_Other_Pulls()
    {
        const string pulls = "dungeon=D\npull.first=/duration=10\n";
        Assert.Contains("first", Items(pulls + "pull.|"));
        Assert.Equal("first+=/", Pick(pulls + "pull.|", "first").Written);
        Assert.Contains("count", Items(pulls + "pull.next=/|"));
        Assert.Contains("boss.1", Items(pulls + "pull.next=/|"));
        Assert.DoesNotContain("count", Items(pulls + "pull.next=/boss.1,|"));
        Assert.DoesNotContain("duration", Items(pulls + "pull.next=/duration=1,|"));
        Assert.Equal(["first"], Items(pulls + "pull.next=/duration=1,chain_with=|"));
        Assert.Empty(Items(pulls + "pull.first+=/duration=1,chain_with=|"));
    }

    [Fact]
    public void A_Name_Has_The_Creatures_Quoted()
    {
        var creature = GameCreatures.All.First(c => c.Name.Contains(' '));
        var part = creature.Name.Split(' ')[0].ToLowerInvariant();
        var text = $"pull.1=/count=1,name=\"{part}|";
        var at = text.IndexOf('|');
        var list = Language.Complete(null, text.Remove(at, 1), at, true)!;
        Assert.Equal($"\"{creature.Name}\"", list.Items.Single(i => i.Text == creature.Name).Written);
        Assert.Equal("pull.1=/count=1,name=".Length, list.From);
    }

    [Fact]
    public void A_Switch_Target_Line_Has_Its_Tokens_Its_Problem_And_Its_Completions()
    {
        const string gunde = "gunde=\"x\"\n";
        var text = gunde + "actions+=/switch_target,target_if=target.is_boss\nactions+=/switch_target";
        var check = Language.Check(null, text)!;
        var keywords = check.Tokens.Where(t => t.Kind == AplTokenKind.Keyword).Select(t => text.Substring(t.Start, t.Length)).ToList();
        Assert.Equal(2, keywords.Count(k => k == AplSwitchTarget.ActionName));
        Assert.Contains(AplActionLine.TargetIfKey, keywords);

        var diagnostic = SimcLanguageServer.Diagnostics(text, check).Single()!;
        Assert.Contains("`switch_target` needs `target_if=<expression>`", (string)diagnostic["message"]!);
        Assert.Equal(2, (int)diagnostic["range"]!["start"]!["line"]!);

        Assert.Contains(AplSwitchTarget.ActionName, Items(gunde + "actions+=/sw|"));
        Assert.Equal([AplActionLine.ConditionKey, AplActionLine.TargetIfKey], Items(gunde + "actions+=/switch_target,|"));
        Assert.Contains("max", Items(gunde + "actions+=/switch_target,target_if=ma|"));
    }

    [Fact]
    public void Every_Profile_Key_Reads()
    {
        foreach (var key in SimcProfile.Keys)
        {
            Assert.DoesNotContain(SimProfile.Problems($"{Hero}{key}=x"), p => p.Problem.StartsWith("unknown key", StringComparison.Ordinal));
        }
        var profile = new SimProfile(new SimcProfile(new CharacterBuild { Hero = "Rime", Name = "x" }, ""), new SimSettings(1, 1, 1)).Format();
        foreach (var line in profile.Split('\n').Skip(1).Where(l => l.Trim().Length > 0))
        {
            var key = SimProfile.KeyOf(line.Trim());
            Assert.True(SimcProfile.Keys.Contains(key) || SimProfile.SettingNames.Contains(key), key);
        }
    }

    [Fact]
    public void Every_Pull_Key_Reads()
    {
        foreach (var key in DungeonProfile.GroupKeys.Concat(DungeonProfile.PullKeys))
        {
            var problems = SimProfile.Problems($"dungeon=D\npull.1=/{key}=1");
            Assert.DoesNotContain(problems, p => p.Problem.Contains("is not a pull option", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Profile_Lines_Are_Spaces_At_The_Same_Offsets()
    {
        var text = Profile.ReplaceLineEndings("\r\n");
        var file = SimcFile.Of(null, text);
        Assert.Equal(text.Length, file.ActionList.Length);
        Assert.Equal([0, 1, 2], file.ProfileLines.Order());
        var lines = file.ActionList.Split('\n');
        Assert.All(lines[..3], line => Assert.Equal("", line.Trim()));
        Assert.Equal(text.Split('\n')[3..], lines[3..]);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Each_Line_Has_Tokens_And_A_Good_Profile_Line_No_Diagnostic(string newLine)
    {
        var text = Profile.ReplaceLineEndings(newLine);
        var check = Language.Check(null, text);
        Assert.NotNull(check);

        var data = SimcLanguageServer.SemanticTokenData(text, check);
        var lines = new List<int>();
        var line = 0;
        for (var i = 0; i < data.Count; i += 5) lines.Add(line += data[i]);
        Assert.Equal([0, 1, 2, 3, 4, 5], lines.Distinct());

        var diagnostics = SimcLanguageServer.Diagnostics(text, check);
        Assert.NotEmpty(diagnostics);
        Assert.All(diagnostics, d => Assert.True((int)d!["range"]!["start"]!["line"]! >= 4));
    }

    [Fact]
    public void An_Action_Line_Completes_And_A_Profile_Line_Does_Not()
    {
        var afterBuff = Profile.IndexOf("buff.", StringComparison.Ordinal) + "buff.".Length;
        Assert.NotEmpty(Language.Complete(null, Profile, afterBuff, false)!.Items);
        Assert.Null(Language.Complete(null, Profile, Profile.IndexOf("161", StringComparison.Ordinal), true));
    }

    [Fact]
    public void The_Extensions_Token_Types_And_Colours_Are_Current()
    {
        var extension = Path.Combine(TestPaths.RepositoryRoot, "src", "FellowshipSim.VsCode");
        var css = Path.Combine(TestPaths.RepositoryRoot, "src", "FellowshipSim.UI", "wwwroot", "css");
        var package = JsonNode.Parse(File.ReadAllText(Path.Combine(extension, "package.json")))!.AsObject();
        var expected = package.DeepClone().AsObject();
        ExtensionContributes.Apply(expected, css);
        Assert.True(JsonNode.DeepEquals(expected, package),
            "package.json's token types or colours are out of date: run `npm run package` in src/FellowshipSim.VsCode.");
    }

    private const string Base = "rime=\"Base\"\ntalents=avalanche\nactions=/call_action_list,name=burst\nactions.burst=/ice_comet\n";

    public static TheoryData<string, string, string, string> Operations() => new()
    {
        { "override.ability.frost_bolt.coefficient=2.2\n" + Base, "override:Keyword .:Operator ability:Keyword .:Operator frost_bolt:Named .:Operator coefficient:Keyword =:Operator 2.2:Number",
            "[override.ability.frost_bolt.coefficient]\n" + Base, "an override is override.<kind>.<record>.<value>=<number>" },
        { "override.ability.frost_bolt.coefficient=2.2\n" + Base, "override:Keyword .:Operator ability:Keyword .:Operator frost_bolt:Named .:Operator coefficient:Keyword =:Operator 2.2:Number",
            "override.[abilty].frost_bolt.coefficient=2.2\n" + Base, "'abilty' is no kind of override (ability, hero, talent, aspect, sigil, protective_enchant, glyph, relic, weapon, legendary, gem)" },
        { Base + "override.ability.frost_bolt.coefficient=2.2", "override:Keyword .:Operator ability:Keyword .:Operator frost_bolt:Named .:Operator coefficient:Keyword =:Operator 2.2:Number",
            Base + "override.ability.[fros_bolt].coefficient=2.2", "Rime has no ability 'fros_bolt'" },
        { Base + "override.ability.ice_blitz.cooldown=90", "override:Keyword .:Operator ability:Keyword .:Operator ice_blitz:Named .:Operator cooldown:Keyword =:Operator 90:Number",
            Base + "override.ability.frost_bolt.[cooldown]=90", "Frost Bolt has no cooldown in this build" },
        { Base + "copy=One\n  override.ability.ice_blitz.cooldown = 90", "override:Keyword .:Operator ability:Keyword .:Operator ice_blitz:Named .:Operator cooldown:Keyword  =:Operator 90:Number",
            Base + "copy=One\n  override.ability.ice_blitz.cooldown = [-1]", "'-1' is not a number of at least 0" },
        { Base + "copy=\"Longer blitz\"", "copy:Keyword =:Operator \"Longer blitz\":Named", Base + "copy=[\"Base\"]", "'Base' is already a profile of this file" },
        { Base + "copy=Longer blitz", "copy:Keyword =:Operator Longer blitz:Named", "copy=[One]\n" + Base, "a copy goes below the profile it copies" },
        { Base + "copy=\"One, two\" , Base", "copy:Keyword =:Operator \"One, two\":Named ,:Operator Base:Named",
            Base + "copy=\"One, two\",[Bass]", "there is no profile 'Bass' above this line" },
        { Base + "copy=One\ntalents=chilling_finesse", "talents:Keyword =:Operator chilling_finesse:Named", Base + "copy=One\ntalents=[nothing]", "no talent 'nothing'" },
        { Base + "copy=One\ntalents+=chilling_finesse", "talents:Keyword +=:Operator chilling_finesse:Named", Base + "copy=One\ntalents+=[nothing]", "no talent 'nothing'" },
        { Base + "copy=One\nactions=/frost_bolt", "actions:List frost_bolt:Cooldown", Base + "copy=One\nactions=/[fros_bolt]", "Rime has no ability named `fros_bolt`." },
        { Base + "copy=One\nactions+=/ice_comet", "actions:List ice_comet:Cooldown", Base + "copy=One\nactions+=/[ice_come]", "Rime has no ability named `ice_come`." },
    };

    [Theory]
    [MemberData(nameof(Operations))]
    public void Each_Operation_Has_Its_Colours_And_Its_Problem_On_Its_Part(string good, string tokens, string marked, string problem)
    {
        foreach (var newLine in new[] { "\n", "\r\n" })
        {
            var text = good.ReplaceLineEndings(newLine);
            var check = Language.Check(null, text)!;
            Assert.Empty(SimcLanguageServer.Diagnostics(text, check));
            var operation = good.StartsWith(Base, StringComparison.Ordinal) ? text.Split('\n').Length - 1 : 0;
            Assert.Equal(tokens, string.Join(' ', LineTokens(text, check, operation)));

            var bad = marked.ReplaceLineEndings(newLine);
            var start = bad.IndexOf('[');
            var end = bad.IndexOf(']') - 1;
            bad = bad.Remove(start, 1).Remove(end, 1);
            var badCheck = Language.Check(null, bad)!;
            var diagnostic = Assert.Single(SimcLanguageServer.Diagnostics(bad, badCheck))!;
            Assert.Contains(problem, (string)diagnostic["message"]!);
            var line = bad[..start].Count(c => c == '\n');
            var lineStart = bad.LastIndexOf('\n', start) + 1;
            Assert.Equal([line, start - lineStart, line, end - lineStart], Range(diagnostic));
            if (problem.Contains("talent", StringComparison.Ordinal)) continue;
            Assert.All(badCheck.Tokens.Where(t => t.Start >= start && t.Start < end && t.Kind != AplTokenKind.Operator), t => Assert.Equal(AplTokenKind.Unknown, t.Kind));
            Assert.All(badCheck.Tokens.Where(t => t.Start < start || t.Start >= end), t => Assert.NotEqual(AplTokenKind.Unknown, t.Kind));
        }
    }

    private static IEnumerable<string> LineTokens(string text, SimcCheck check, int line)
    {
        var map = new LineMap(text);
        return check.Tokens.OrderBy(t => t.Start).Where(t => map.PositionOf(t.Start).Line == line).Select(t => $"{text.Substring(t.Start, t.Length)}:{t.Kind}");
    }

    private static int[] Range(JsonNode diagnostic)
    {
        var range = diagnostic["range"]!;
        return [(int)range["start"]!["line"]!, (int)range["start"]!["character"]!, (int)range["end"]!["line"]!, (int)range["end"]!["character"]!];
    }

    private static string Applied(string text, string item)
    {
        var at = text.IndexOf('|');
        text = text.Remove(at, 1);
        var list = Language.Complete(null, text, at, true)!;
        return text[..list.From] + list.Items.Single(i => i.Text == item).Written + text[list.To..];
    }

    private static string Detail(string text, string item) => Pick(text, item).Node.Detail;

    [Theory]
    [InlineData("{0}\nrime=\"Base\"\ntalents=avalanche")]
    [InlineData("rime=\"Base\"\n{0}\ntalents=avalanche")]
    [InlineData("rime=\"Base\"\ncopy=One\n{0}\ntalents=avalanche")]
    public void Each_Part_Of_An_Override_Completes_In_Each_Section(string file)
    {
        string At(string line) => file.Replace("{0}", line);

        Assert.Equal(At("override."), Applied(At("over|"), "override"));
        Assert.Contains("override", Items(At("|")));
        Assert.Equal(EngineOverrideLine.KindNames, Items(At("override.|")));
        Assert.Equal(At("override.ability."), Applied(At("override.ab|"), "ability"));
        Assert.Equal(At("override.ability.frost_bolt."), Applied(At("override.ability.fro|"), "frost_bolt"));
        Assert.Equal("Frost Bolt", Detail(At("override.ability.|"), "frost_bolt"));
        Assert.Equal(["coefficient", "cast_time", "damage_multiplier", "intellect_coefficient", "resource_gain"], Items(At("override.ability.frost_bolt.|")));
        Assert.Equal(["coefficient", "cast_time", "damage_multiplier", "intellect_coefficient", "resource_gain"], Items(At("override.ability.frostbolt.|")));
        Assert.Equal("2.017", Detail(At("override.ability.frost_bolt.|"), "coefficient"));
        Assert.Equal(At("override.ability.frost_bolt.coefficient="), Applied(At("override.ability.frost_bolt.co|"), "coefficient"));
        Assert.Equal(At("override.ability.frost_bolt.coefficient=2"), Applied(At("override.ability.fro|.coefficient=2"), "frost_bolt"));
        Assert.Equal(At("override.ability.frost_bolt.coefficient=2"), Applied(At("override.ability.frost_bolt.cast|_time=2").Replace("cast|", "c|"), "coefficient"));
        Assert.Empty(Items(At("override.gem.|")));
        Assert.Empty(Items(At("override.ability.frost_bolt.coefficient=|")));
        Assert.Empty(Items(At("override.ability.frost_bolt.coefficient.|")));
    }

    [Fact]
    public void An_Override_With_No_Hero_Completes_To_Its_Kind()
    {
        Assert.Equal(EngineOverrideLine.KindNames, Items("override.|"));
        Assert.Empty(Items("override.ability.|"));
    }

    [Fact]
    public void A_Name_With_Several_Coefficients_Has_No_Coefficient_To_Complete() =>
        Assert.DoesNotContain("coefficient", Items("ardeos=\"x\"\noverride.ability.incinerate.|"));

    [Fact]
    public void Every_Completed_Value_Is_Accepted()
    {
        foreach (var hero in BuildHeroes.Names)
        {
            var build = new CharacterBuild { Hero = hero, Name = "x" };
            var names = OverrideNames.Of(build);
            var lines = EngineOverrideLine.Kinds.SelectMany(kind => names.Records(kind).SelectMany(r => r.Values
                .Select(v => EngineOverrideLine.Format(new EngineOverride(kind, r.Slug, v.Name, v.Default))))).ToList();
            Assert.NotEmpty(lines);
            Assert.Empty(SimProfile.Problems($"{AplNames.Slug(hero)}=\"x\"\n{string.Join('\n', lines)}"));
        }
    }

    [Fact]
    public void A_Talents_Ability_Completes_In_The_Section_With_The_Talent()
    {
        const string file = "{0}\nxavian=\"Base\"\n{1}\ncopy=One\ntalents=invictus\n{2}\ncopy=Two,Base\n{3}";
        string At(int section) => string.Join(section < 0 ? "" : "override.ability.invic|", file.Split($"{{{section}}}"));
        string Clean(string text) => Enumerable.Range(0, 4).Aggregate(text, (all, n) => all.Replace($"{{{n}}}", ""));

        Assert.Equal(["invictus"], Items(Clean(At(0))));
        Assert.Empty(Items(Clean(At(1))));
        Assert.Equal(["invictus"], Items(Clean(At(2))));
        Assert.Empty(Items(Clean(At(3))));
    }

    [Fact]
    public void A_Copy_Line_Completes_Below_The_Hero_Line_With_The_Profiles_Above()
    {
        Assert.Equal(Base + "copy=\"", Applied(Base + "cop|", "copy"));
        Assert.DoesNotContain("copy", Items("cop|\n" + Base));
        Assert.DoesNotContain("copy", Items("cop|"));
        const string copies = Base + "copy=\"Longer blitz\"\ncopy=\"One, two\",Base\n";
        Assert.Equal(["Base", "Longer blitz", "One, two"], Items(copies + "copy=Last,|\ncopy=After"));
        Assert.Empty(Items(copies + "copy=La|"));
        Assert.Empty(Items("copy=Last,|\n" + Base));
        Assert.Equal(copies + "copy=Last,Base\ncrit_rating=1", Applied(copies + "copy=Last,|\ncrit_rating=1", "Base"));
        Assert.Equal(copies + "copy=Last, \"Longer blitz\"\r\ncrit_rating=1", Applied(copies + "copy=Last, \"Lon|ger things\"\r\ncrit_rating=1", "Longer blitz"));
        Assert.Equal(copies + "copy=\"a, b\",\"One, two\"", Applied(copies + "copy=\"a, b\",One|", "One, two"));
    }

    [Fact]
    public void A_Copys_Section_Lists_Its_Character_Keys_And_Leaves_Out_Its_Own()
    {
        const string file = Base + "copy=One\ncrit_rating=1\n|\ncopy=Two\nhaste_rating=1";
        var keys = Items(file).ToList();
        Assert.Equal(["actions", .. SimcProfile.Keys.Where(k => k != "crit_rating"), "override", "copy"], keys);
        Assert.DoesNotContain("talents", Items(Base + "|\ncopy=One"));
        Assert.Contains("crit_rating", Items(Base + "|\ncopy=One\ncrit_rating=1"));
        Assert.Contains("role", Items(Base + "copy=One\nparty_member=A\n|"));
        Assert.DoesNotContain("role", Items(Base + "party_member=A\ncopy=One\n|"));
    }

    [Fact]
    public void A_Line_That_Replaces_Or_Adds_In_A_Copy_Completes()
    {
        const string copy = Base + "copy=One\n";
        Assert.Equal(copy + "talents=", Applied(copy + "tal|", "talents"));
        Assert.Equal(copy + "talents=chilling_finesse", Applied(copy + "talents=chill|", "chilling_finesse"));
        Assert.Equal(copy + "talents+=chilling_finesse", Applied(copy + "talents+=chill|", "chilling_finesse"));
        Assert.Equal(copy + "actions=/frost_bolt", Applied(copy + "actions=/frost|", "frost_bolt"));
        Assert.Equal(copy + "actions+=/ice_comet", Applied(copy + "actions+=/ice_co|", "ice_comet"));
    }

    [Fact]
    public void A_Copy_Completes_The_Lists_Of_Its_Source_And_Its_Own()
    {
        const string file = Base + "copy=One\nactions.first=/ice_comet\ncopy=Two,Base\nactions.second=/ice_comet\n";
        Assert.Equal(["burst", "second"], Items(file + "actions+=/call_action_list,name=|"));
        Assert.Equal(["burst"], Items(Base + "actions+=/call_action_list,name=|\ncopy=One\nactions.first=/ice_comet"));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void A_Copy_Calls_The_Lists_Of_Its_Source_And_A_Missing_List_Is_A_Problem_Of_Its_Line(string newLine)
    {
        var good = (Base + "copy=One\nactions+=/call_action_list,name=burst").ReplaceLineEndings(newLine);
        Assert.Empty(SimcLanguageServer.Diagnostics(good, Language.Check(null, good)));

        var missing = (Base + "copy=One\nactions.first=/ice_comet\ncopy=Two,Base\nactions+=/call_action_list,name=first\ncopy=Three").ReplaceLineEndings(newLine);
        var diagnostic = Assert.Single(SimcLanguageServer.Diagnostics(missing, Language.Check(null, missing)))!;
        Assert.Contains("No action list named `first`", (string)diagnostic["message"]!);
        Assert.Equal([7, 32, 7, 37], Range(diagnostic));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void An_Action_Error_Is_Of_Its_Own_Section(string newLine)
    {
        var text = (Base + "actions+=/frost_bolt,if=(\ncopy=One\nactions+=/ice_comet,if=)\ncopy=Two").ReplaceLineEndings(newLine);
        var check = Language.Check(null, text)!;
        Assert.Equal([4, 6], SimcLanguageServer.Diagnostics(text, check).Select(d => Range(d!)[0]));
        Assert.Equal([true, true, false], check.ActionLists.Select(l => l.Error != null));
    }

    [Fact]
    public void A_Copy_That_Adds_To_A_Profile_With_No_Actions_Has_Its_Own_Lines_Alone()
    {
        const string text = "rime=\"Base\"\ncopy=One\nactions+=/call_action_list,name=burst\nactions.burst=/ice_comet";
        Assert.Equal("actions+=/call_action_list,name=burst\nactions.burst=/ice_comet", SimcFile.Of(null, text).Sections[1].ActionList.Trim());
        Assert.Empty(SimcLanguageServer.Diagnostics(text, Language.Check(null, text)));
    }

    [Fact]
    public void Each_Section_Has_The_Action_Lines_Of_Its_Profiles_Sim()
    {
        const string text = "# top\nactions.top=/ice_comet\n" + Base + "copy=One\nactions=/frost_bolt\nseed=3\nactions+=/ice_blitz\ncopy=Two,Base\nactions.burst+=/frost_bolt\ncopy=\"Three, last\",One\nactions.burst=/ice_blitz\n";
        foreach (var newLine in new[] { "\n", "\r\n" })
        {
            var written = text.ReplaceLineEndings(newLine);
            var sections = SimcFile.Of(null, written).Sections;
            var profiles = SimProfileFile.Parse(written).Profiles.Select(p => SimProfile.Parse(p.Text).Profile).ToList();
            Assert.Equal(["Base", "One", "Two", "Three, last"], sections.Select(s => s.Name));
            for (var i = 0; i < sections.Count; i++)
            {
                Assert.Equal(written.Length, sections[i].ActionList.Length);
                Assert.Equal(ActionLines(profiles[i].ActionList), ActionLines(sections[i].ActionList));
                Assert.Equal(written.Split('\n').Select(l => l.Length), sections[i].ActionList.Split('\n').Select(l => l.Length));
            }
        }
    }

    private static string[] ActionLines(string list) => [.. list.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("actions", StringComparison.Ordinal))];

    [Fact]
    public void The_Tokens_Of_A_File_With_Sections_Are_The_Same_With_Either_Line_Ending()
    {
        const string text = "# top\noverride.ability.frost_bolt.coefficient=2.2\n" + Base + "# a copy\ncopy=\"Longer blitz\"\noverride.ability.ice_blitz.cooldown=90\n\ncopy=Two,Base\ntalents+=chilling_finesse\nactions+=/frost_bolt,if=buff.\n";
        var data = SimcLanguageServer.SemanticTokenData(text, Language.Check(null, text));
        var windows = text.ReplaceLineEndings("\r\n");
        Assert.NotEmpty(data);
        Assert.Equal(data, SimcLanguageServer.SemanticTokenData(windows, Language.Check(null, windows)));
    }

    [Fact]
    public void An_Unfinished_Override_Above_The_Hero_Line_Leaves_The_File_Its_Hero()
    {
        const string text = "override.ability.\n" + Base;
        var check = Language.Check(null, text)!;
        Assert.Equal([new SimProfileProblem(1, EngineOverrideLine.KeyProblem, new LinePlace(0, 17))], check.Problems);
        Assert.Single(check.ActionLists);
    }

    [Fact]
    public void A_Cards_Override_Lines_Have_The_Names_And_Problems_Of_Its_Build()
    {
        string[] keys = [SimProfile.Override];
        var build = new CharacterBuild { Hero = "Rime", Name = "x" };
        const string text = "override.ability.frost_bolt.coefficient=2.2\n override.ability.fros_bolt.coefficient=2.2";
        Assert.Equal([new SimProfileProblem(2, "Rime has no ability 'fros_bolt'", new LinePlace(18, 9))], SimcLanguage.CheckLines(text, keys, [build])!.Problems);
        Assert.Empty(SimcLanguage.CheckLines(text, keys)!.Problems);
        Assert.Equal("seed is not a line of this card: its lines are override", Assert.Single(SimcLanguage.CheckLines("seed=1", keys, [build])!.Problems).Problem);
        Assert.Contains(SimcLanguage.CompleteLines("override.ability.", 17, true, keys, build)!.Items, i => i.Text == "frost_bolt");
        Assert.Equal("override.", Assert.Single(SimcLanguage.CompleteLines("over", 4, true, keys, build)!.Items).Written);
        Assert.Null(SimcLanguage.CompleteLines("override.ability.", 17, true, [SimProfile.Seed], build));
    }

    [Fact]
    public void Every_Colour_Of_An_Override_And_A_Copy_Is_In_The_Extension()
    {
        var package = JsonNode.Parse(File.ReadAllText(Path.Combine(TestPaths.RepositoryRoot, "src", "FellowshipSim.VsCode", "package.json")))!;
        var rules = package["contributes"]!["configurationDefaults"]!["editor.semanticTokenColorCustomizations"]!["rules"]!;
        AplTokenKind[] kinds = [AplTokenKind.Keyword, AplTokenKind.Named, AplTokenKind.Operator, AplTokenKind.Number, AplTokenKind.Unknown];
        Assert.All(kinds, k => Assert.NotNull(rules[$"{SemanticTokenTypes.Of(k)}:{ExtensionContributes.Language}"]?["foreground"]));
    }

    public static TheoryData<OverrideKind, int> KindsInSections()
    {
        var cases = new TheoryData<OverrideKind, int>();
        foreach (var kind in OverrideValues.All.Select(value => value.Kind).Distinct())
        {
            for (var section = 0; section < 3; section++) cases.Add(kind, section);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(KindsInSections))]
    public void A_Line_Of_Each_Kind_Has_Its_Colours_Its_Problem_And_Its_Completion_In_Each_Section(OverrideKind kind, int section)
    {
        var known = OverrideBuilds.LineOf(kind)!;
        var profile = new SimcProfile(known.Build, "").Format();
        string File(string line) => section switch { 0 => $"{line}\n{profile}", 1 => $"{profile}{line}\n", _ => $"{profile}copy=One\n{line}\n" };
        var word = EngineOverrideLine.KindNames[(int)kind];
        var (record, value) = (known.Record.Slug, known.Value.Name);

        var text = File(known.Text);
        var check = Language.Check(null, text)!;
        Assert.Empty(SimcLanguageServer.Diagnostics(text, check));
        Assert.Equal($"override:Keyword .:Operator {word}:Keyword .:Operator {record}:Named .:Operator {value}:Keyword =:Operator {AbilityFields.Text(known.Value.Default)}:Number",
            string.Join(' ', LineTokens(text, check, text[..text.IndexOf(known.Text, StringComparison.Ordinal)].Count(c => c == '\n'))));

        var bad = File($"override.{word}.{record}.nothing=1");
        var diagnostic = Assert.Single(SimcLanguageServer.Diagnostics(bad, Language.Check(null, bad)!))!;
        Assert.Contains($"'nothing' is no value of {record} (", (string)diagnostic["message"]!);

        Assert.Contains(record, Items(File($"override.{word}.{record[..^1]}|")));
        Assert.Equal(File($"override.{word}.{record}."), Applied(File($"override.{word}.{record[..^1]}|"), record));
        Assert.Equal(File($"override.{word}.{record}.{value}="), Applied(File($"override.{word}.{record}.{value[..^1]}|"), value));
        Assert.Equal(AbilityFields.Text(known.Value.Default), Detail(File($"override.{word}.{record}.{value[..^1]}|"), value));
    }

    [Fact]
    public void A_Talents_Values_Complete_With_The_Talent_And_A_Gear_Records_When_It_Is_Equipped()
    {
        Assert.Equal(["comet_spacing_seconds", "comets_from_striking_trice", "comets_from_striking_twice", "multi_strike_chance_to_strike_trice", "multi_strike_chance_to_strike_twice"],
            Items(Base + "override.talent.avalanche.|"));
        Assert.Equal(["avalanche"], Items(Base + "override.talent.|"));
        Assert.Empty(Items("rime=\"x\"\noverride.talent.|"));
        Assert.Empty(Items("rime=\"x\"\noverride.talent.avalanche.|"));
        foreach (var kind in new[] { OverrideKind.Aspect, OverrideKind.Sigil, OverrideKind.ProtectiveEnchant, OverrideKind.Glyph, OverrideKind.Relic, OverrideKind.Weapon, OverrideKind.Legendary })
        {
            Assert.Empty(Items($"rime=\"x\"\noverride.{EngineOverrideLine.KindNames[(int)kind]}.|"));
        }
    }
}
