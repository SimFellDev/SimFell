using FellowshipSim.Reports;

namespace FellowshipSim.Tests;

public class SimReportTypesTests
{
    private const string WriteVariable = "SIMFELL_WRITE_REPORT_TYPES";

    private static string File { get; } = Path.Combine(TestPaths.RepositoryRoot, "src", "FellowshipSim.Reports", "client", "src", "simReport.ts");

    [Fact]
    public void The_Report_Clients_Types_Are_The_Records_Of_Its_Data()
    {
        string types = TypeScriptTypes.Of(typeof(SimReportData));
        if (Environment.GetEnvironmentVariable(WriteVariable) == "1") System.IO.File.WriteAllText(File, types);

        Assert.True(types == System.IO.File.ReadAllText(File).ReplaceLineEndings("\n"),
            $"{File} differs from SimReportData's records. Run this test with {WriteVariable}=1 to write it.");
    }
}
