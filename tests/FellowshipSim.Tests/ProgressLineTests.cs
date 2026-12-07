using FellowshipSim.Cli;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class ProgressLineTests
{
    private static readonly SimProgress Half = new(1, 2);

    [Fact]
    public void One_Profiles_Line_Has_The_Fights_And_The_Fraction()
    {
        var writer = new StringWriter();

        new ProgressLine(writer).Report(Half);

        Assert.Equal($"\r1/2 fights ({0.5:P0})", writer.ToString());
    }

    [Fact]
    public void A_Line_Of_Several_Profiles_Names_The_Profile_And_Its_Place_In_The_Run()
    {
        var writer = new StringWriter();

        new ProgressLine(writer, "hr_rime", 1, 3).Report(Half);

        Assert.Equal($"\rhr_rime (2 of 3): 1/2 fights ({0.5:P0})", writer.ToString());
    }

    [Fact]
    public void Clear_Blanks_The_Line_And_Ends_Its_Reports()
    {
        var writer = new StringWriter();
        var line = new ProgressLine(writer, "hr_rime", 0, 2);
        line.Report(Half);
        int width = writer.ToString().Length - 1;

        line.Clear();
        line.Report(Half);

        Assert.EndsWith('\r' + new string(' ', width) + '\r', writer.ToString());
    }
}
