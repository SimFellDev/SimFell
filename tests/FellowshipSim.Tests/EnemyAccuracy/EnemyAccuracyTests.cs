using FellowshipSim.Core.Domain;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// The enemy accuracy measure of one dungeon over its whole-fight files in data/fights (<see cref="EnemyAccuracyMeasure"/>,
/// docs/ENEMY_ACCURACY.md). ACCURACY_DUNGEON names the dungeon; without it, or with no fight of it, the test does nothing.
/// The file is data/accuracy/enemies/&lt;Dungeon&gt;/&lt;label&gt;.txt, the label from ACCURACY_LABEL (default: the time).
/// ACCURACY_ITERATIONS sets the sim fights of each file (default 200), on ACCURACY_THREADS threads (default 8, at most 8).
/// Run with: ACCURACY_DUNGEON="Cithrel's Fall" ACCURACY_LABEL=baseline dotnet test -c Release --filter EnemyAccuracyTests
/// ACCURACY_HERO_ROLE=healer has the fight's healer as the hero and writes &lt;label&gt;.healer.txt, with each fight's
/// tank-hero sim beside its healer-hero sim (<see cref="EnemyHeroComparison"/>).
/// </summary>
public class EnemyAccuracyTests(ITestOutputHelper output)
{
    [Fact]
    public void Enemy_Accuracy_Over_A_Dungeons_Fights()
    {
        string? dungeon = Environment.GetEnvironmentVariable("ACCURACY_DUNGEON");
        string label = Environment.GetEnvironmentVariable("ACCURACY_LABEL") is { Length: > 0 } l ? l : DateTime.Now.ToString("yyyyMMdd-HHmmss");
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("ACCURACY_ITERATIONS"), out int n) ? n : EnemyAccuracyMeasure.DefaultIterations;
        int threads = int.TryParse(Environment.GetEnvironmentVariable("ACCURACY_THREADS"), out int t) ? t : EnemyAccuracyMeasure.DefaultThreads;
        var role = Enum.TryParse(Environment.GetEnvironmentVariable("ACCURACY_HERO_ROLE"), true, out Role r) ? r : Role.Tank;
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        string? file = EnemyAccuracyMeasure.Run(dungeon, label, iterations, threads, WholeFightFiles.All(),
            Path.Combine(library.DataDirectory, "accuracy", "enemies"), output.WriteLine, role);
        if (file == null)
        {
            output.WriteLine(string.IsNullOrWhiteSpace(dungeon) ? "ACCURACY_DUNGEON is not set; nothing to measure." : $"No fight of {dungeon} in {library.FightsDirectory}.");
            return;
        }
        output.WriteLine(File.ReadAllText(file));
        output.WriteLine($"-> {file}");
    }
}
