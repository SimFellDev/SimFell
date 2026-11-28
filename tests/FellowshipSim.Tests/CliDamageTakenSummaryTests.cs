using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

/// <summary>The command line's text summary of damage taken: a damage pattern kind's rows of several enemies are one row of its name.</summary>
public class CliDamageTakenSummaryTests
{
    private static DamageTakenReport Row(string name, int id, string creature, double amount) =>
        new(name, id, creature, Hits: 1, Unmitigated: amount, Mitigated: 0, Blocked: 0, Absorbed: 0, Amount: amount,
            Misses: 0, Dodges: 0, Parries: 0, Blocks: 0, Crits: 0, Share: 0);

    private static IReadOnlyList<string> TakenLines(SimResult result)
    {
        var lines = Cli.TextSummary.Format(result).Split('\n').Select(l => l.TrimEnd()).ToList();
        int at = lines.IndexOf("DTPS by enemy ability");
        return [.. lines.Skip(at + 1).TakeWhile(l => l.Length > 0).Select(l => string.Join(' ', l.Split(' ', StringSplitOptions.RemoveEmptyEntries)))];
    }

    [Fact]
    public void A_Kinds_Rows_Of_Several_Enemies_Are_One_Row_With_Their_Sum()
    {
        var result = new SimResult(0, 0, 0, 0, new Dictionary<string, double>(), 1, 10) with
        {
            DamageTaken =
            [
                Row("auto_attack", DamagePattern.AbilityId, "Cithrel", 400),
                Row("aoe", DamagePattern.AbilityId, "Cithrel", 300),
                Row("auto_attack", DamagePattern.AbilityId, "Coldbrine Fiend", 250),
                Row("Cleave", 42, "Cithrel", 100),
                Row("Cleave", 42, "Coldbrine Fiend", 50),
            ],
        };
        Assert.Equal(["auto_attack 65.0", "aoe 30.0", "Cleave 10.0", "Cleave 5.0"], TakenLines(result));
    }
}
