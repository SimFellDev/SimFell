using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class RawFightMemoryTests(ITestOutputHelper output)
{
    private const long ScriptBuildBudget = 64L << 20;

    [Theory]
    [InlineData("T2qLPpmMkrAtJ9B1", 18, 4)]
    [InlineData("rf7qpV3tATCx86hN", 6, 83)]
    public async Task A_Long_Fight_Is_Read_In_Place(string reportCode, int fightId, int playerId)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        if (!library.HasRawFight(reportCode, fightId, playerId))
        {
            output.WriteLine($"Player {playerId}'s fight {fightId} of {reportCode} is not in {library.FightsDirectory}.");
            return;
        }
        byte[] fight = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);

        long before = GC.GetAllocatedBytesForCurrentThread();
        byte[] script = ReplayScriptBuilder.Build(fight, playerId);
        long scriptBuild = GC.GetAllocatedBytesForCurrentThread() - before;

        output.WriteLine($"Replay script {script.Length >> 20} MB, build {scriptBuild >> 20} MB allocated.");
        Assert.InRange(scriptBuild, 0, script.Length + ScriptBuildBudget);
    }
}
