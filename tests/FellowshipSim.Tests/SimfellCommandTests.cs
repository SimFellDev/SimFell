using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using FellowshipSim.Cli;

namespace FellowshipSim.Tests;

public class SimfellCommandTests
{
    private static ParseResult Parse(string commandLine) => new SimfellCommand().Parse(commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries), SimfellCommand.ParserConfiguration);

    private static string Help(params string[] args)
    {
        var parse = new SimfellCommand().Parse(args, SimfellCommand.ParserConfiguration);
        Assert.IsType<HelpAction>(parse.Action).MaxWidth = 1000;
        var output = new StringWriter();
        Assert.Equal(0, parse.Invoke(new InvocationConfiguration { Output = output }));
        return output.ToString();
    }

    [Fact]
    public void Help_Has_Every_Option_With_Its_Value_And_Its_Description()
    {
        var command = new SimfellCommand();

        string help = Help("--help");

        Assert.Equal(
            ["--help", "--profile", "--iterations", "--target-error", "--duration", "--dungeon", "--targets", "--seed", "--threads", "--reactions", "--proc-reaction",
             "--import-fight", "--player", "--print-profile", "--format", "--output"],
            command.Options.Select(o => o.Name));
        Assert.All(command.Options, o => Assert.Contains(o.HelpName == null ? o.Name : $"{o.Name} <{o.HelpName}>", help));
        Assert.All(command.Options, o => Assert.Contains(o.Description!, help));
        Assert.Contains("-h, --help", help);
        Assert.DoesNotContain("--version", help);
    }

    [Fact]
    public void The_Command_Has_No_Directive() => Assert.Empty(new SimfellCommand().Directives);

    [Fact]
    public void A_Value_Starting_With_An_At_Sign_Is_The_Value_As_Written()
    {
        var parse = Parse("--profile @x.simc --profile b.simc --output @out.txt");

        Assert.Empty(parse.Errors);
        Assert.Equal(["@x.simc", "b.simc"], CliOptions.Of(parse).ProfilePaths);
        Assert.Equal("@out.txt", CliOptions.Of(parse).OutputPath);
    }

    [Theory]
    [InlineData("[suggest]", "[suggest]")]
    [InlineData("[diagram] --profile a.simc", "[diagram]")]
    [InlineData("[suggest:3] [env:A=B] --profile a.simc", "[suggest:3]", "[env:A=B]")]
    public void A_Directive_Token_Has_The_Librarys_Error_Of_An_Unrecognized_Argument(string commandLine, params string[] tokens)
    {
        string unrecognized = Assert.Single(Parse("--profile a.simc --bogus").Errors).Message;

        Assert.Contains("'--bogus'", unrecognized);
        Assert.Equal(tokens.Select(t => unrecognized.Replace("--bogus", t)), SimfellCommand.DirectiveErrors(Parse(commandLine)));
    }

    [Fact]
    public void A_Command_Line_With_No_Directive_Token_Has_No_Directive_Error()
    {
        Assert.Empty(SimfellCommand.DirectiveErrors(Parse("--profile a.simc --iterations 5")));
        Assert.Empty(SimfellCommand.DirectiveErrors(Parse("--profile [a].simc --output [suggest]")));
    }

    [Fact]
    public void Help_Has_The_Commands_Paragraphs_And_The_Default_Format()
    {
        string help = Help("--help");

        Assert.All(SimfellCommand.Summary.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), paragraph => Assert.Contains(paragraph, help));
        Assert.Contains($"--format <{string.Join('|', SimfellCommand.Formats)}>", help);
        Assert.Contains($": {SimfellCommand.NameOf(CliOutputFormat.Text)}]", help);
        Assert.Equal(["text", "json", "html"], SimfellCommand.Formats);
    }

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("-?")]
    public void Help_Wins_Over_The_Other_Options_And_Their_Errors(string flag)
    {
        Assert.Equal(Help("--help"), Help("--iterations", "5", flag));
        Assert.Equal(Help("--help"), Help("--profile", "a.simc", "--iterations", "none", "--bogus", flag));
    }

    [Theory]
    [InlineData("--iterations 5")]
    [InlineData("--profile")]
    [InlineData("--profile --iterations 5")]
    [InlineData("--profile a.simc --iterations 0")]
    [InlineData("--profile a.simc --duration -1")]
    [InlineData("--profile a.simc --threads two")]
    [InlineData("--profile a.simc --format xml")]
    [InlineData("--profile a.simc --format TEXT")]
    [InlineData("--profile a.simc --bogus 1")]
    [InlineData("a.simc")]
    [InlineData("--profile a.simc --import-fight f.raw.json")]
    [InlineData("--profile a.simc --player 66")]
    [InlineData("--profile a.simc --import-fight f.raw.json --player 66 --dungeon Default")]
    [InlineData("--profile a.simc --import-fight")]
    [InlineData("--profile a.simc --profile b.simc --format xml")]
    [InlineData("--profile a.simc --output")]
    [InlineData("--profile a.simc --profile b.simc --print-profile")]
    [InlineData("--profile a.simc --profile b.simc --import-fight f.raw.json --player 66")]
    [InlineData("--profile a.simc --profile b.simc --player 66")]
    [InlineData("--profile a.simc --profile")]
    [InlineData("--profile --profile a.simc")]
    [InlineData("--profile a.simc --format --format json")]
    [InlineData("--profile a.simc b.simc")]
    [InlineData("--profile a.simc --iterations 5 7")]
    [InlineData("--profile a.simc --print-profile true")]
    [InlineData("--profile a.simc --reactions maybe")]
    [InlineData("--version")]
    [InlineData("--profile a.simc --version")]
    [InlineData("--profile a.simc [suggest]")]
    public void Malformed_Command_Line_Is_A_Usage_Error(string commandLine)
    {
        var parse = Parse(commandLine);

        Assert.NotEmpty(parse.Errors);
        Assert.IsType<ParseErrorAction>(parse.Action);
    }

    [Theory]
    [InlineData("--iterations 5", "--profile")]
    [InlineData("--profile", "--profile")]
    [InlineData("--profile a.simc --bogus 1", "--bogus")]
    [InlineData("a.simc", "a.simc")]
    [InlineData("--profile a.simc b.simc", "b.simc")]
    [InlineData("--profile a.simc --output", "--output")]
    [InlineData("--profile a.simc --format xml", "xml")]
    [InlineData("--profile a.simc --reactions maybe", "maybe")]
    [InlineData("--profile a.simc --print-profile true", "true")]
    [InlineData("--version", "--version")]
    [InlineData("--profile a.simc --version", "--version")]
    public void A_Usage_Error_Of_The_Library_Names_Its_Option_Or_Value(string commandLine, string named) =>
        Assert.Contains(Parse(commandLine).Errors, e => e.Message.Contains(named));

    [Theory]
    [InlineData("--iterations 0", "--iterations is a whole number of at least 1, not '0'.")]
    [InlineData("--iterations abc", "--iterations is a whole number of at least 1, not 'abc'.")]
    [InlineData("--targets 0", "--targets is a whole number of at least 1, not '0'.")]
    [InlineData("--threads two", "--threads is a whole number of at least 1, not 'two'.")]
    [InlineData("--seed 1.5", "--seed is a whole number, not '1.5'.")]
    [InlineData("--duration -1", "--duration is a number of seconds above 0, not '-1'.")]
    [InlineData("--duration 0", "--duration is a number of seconds above 0, not '0'.")]
    [InlineData("--duration Infinity", "--duration is a number of seconds above 0, not 'Infinity'.")]
    [InlineData("--target-error -2", "--target-error is a percent of at least 0, not '-2'.")]
    [InlineData("--proc-reaction soon", "--proc-reaction is a number of milliseconds of at least 0, not 'soon'.")]
    [InlineData("--import-fight f.raw.json", "--import-fight needs --player: the player of the fight the hero plays as.")]
    [InlineData("--player 66", "--player is a player of --import-fight's fight, and there is no --import-fight.")]
    [InlineData("--import-fight f.raw.json --player 66 --dungeon Default", "--dungeon and --import-fight both set the dungeon: give one of them.")]
    [InlineData("--profile b.simc --print-profile", "--print-profile writes one profile, and there are 2 --profile options.")]
    [InlineData("--profile b.simc --profile c.simc --import-fight f.raw.json --player 66", "--import-fight is a fight for one profile, and there are 3 --profile options.")]
    public void A_Usage_Error_Of_A_SimFell_Rule_Has_The_Rules_Message(string options, string message) =>
        Assert.Equal([message], Parse("--profile a.simc " + options).Errors.Select(e => e.Message));

    [Theory]
    [InlineData("--profile a.simc --profile", "--profile needs a value.")]
    [InlineData("--profile a.simc --iterations 5 --iterations", "--iterations needs a value.")]
    [InlineData("--profile a.simc --format json --format", "--format needs a value.")]
    [InlineData("--profile a.simc --output a.txt --output", "--output needs a value.")]
    public void A_Repeated_Option_With_No_Value_Is_A_Usage_Error(string commandLine, string message) =>
        Assert.Equal([message], Parse(commandLine).Errors.Select(e => e.Message));

    [Fact]
    public void A_Blank_Profile_Is_A_Usage_Error()
    {
        Assert.Equal(["--profile is required."], new SimfellCommand().Parse(["--profile", " "], SimfellCommand.ParserConfiguration).Errors.Select(e => e.Message));
        Assert.Equal(["--profile is required."], new SimfellCommand().Parse(["--profile", "a.simc", "--profile", ""], SimfellCommand.ParserConfiguration).Errors.Select(e => e.Message));
    }

    [Fact]
    public void A_Dungeon_Neither_Built_In_Nor_A_File_Is_A_Usage_Error()
    {
        string message = Assert.Single(Parse("--profile a.simc --dungeon no-such-dungeon.simc").Errors).Message;

        Assert.StartsWith("--dungeon is a built-in dungeon or a dungeon file: ", message);
    }

    [Fact]
    public void Every_Broken_Rule_Has_Its_Message()
    {
        Assert.Equal(
            [
                "--import-fight needs --player: the player of the fight the hero plays as.",
                "--dungeon and --import-fight both set the dungeon: give one of them.",
                "--import-fight is a fight for one profile, and there are 2 --profile options.",
                "--print-profile writes one profile, and there are 2 --profile options.",
            ],
            Parse("--profile a.simc --profile b.simc --import-fight f.raw.json --dungeon Default --print-profile").Errors.Select(e => e.Message));
    }

    [Fact]
    public void A_Command_Line_With_No_Error_Has_The_Commands_Action()
    {
        var command = new SimfellCommand();
        command.SetAction(_ => 7);

        var parse = command.Parse(["--profile", "a.simc", "--seed", "-7"], SimfellCommand.ParserConfiguration);

        Assert.Empty(parse.Errors);
        Assert.Equal(7, parse.Invoke());
    }
}
