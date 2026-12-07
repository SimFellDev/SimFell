using System.Globalization;
using System.Text;
using FellowshipSim.Core;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Balance;

public sealed record BalancePlan(BalanceSettings Settings, IReadOnlyList<BalanceEntry> Entries)
{
    public static BalancePlan For(BalanceSettings settings, IReadOnlyList<BalanceEntry>? replacements = null)
    {
        var replaced = new Dictionary<string, BalanceEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var replacement in replacements ?? [])
        {
            string hero = CatalogName(replacement.Hero)
                ?? throw new SimEngineException($"{replacement.Hero} is no hero of the engine ({string.Join(", ", HeroNames)}).");
            replaced[hero] = replacement with { Hero = hero };
        }
        var entries = HeroNames.Select(hero => replaced.TryGetValue(hero, out var entry)
            ? entry
            : new BalanceEntry(hero, BalanceProfiles.ProfileName,
                BalanceProfiles.Read(hero) ?? throw new SimEngineException($"{hero} has no balance profile."))).ToList();
        return new BalancePlan(settings, entries);
    }

    public SimProfile SimProfileOf(BalanceEntry entry)
    {
        var text = new StringBuilder(entry.ProfileText);
        text.AppendLine();
        text.AppendLine(DefaultDungeons.Default.Format());
        text.AppendLine(Line(SimProfile.Iterations, Settings.Iterations));
        if (Settings.TargetError > 0) text.AppendLine(Line(SimProfile.TargetError, Settings.TargetError));
        text.AppendLine(Line(SimProfile.Seed, Settings.FirstSeed));
        if (Settings.DegreeOfParallelism is { } threads) text.AppendLine(Line(SimProfile.Threads, threads));
        if (GameHeroData.ByName(entry.Hero)?.Role is Role.Tank or Role.Healer) text.AppendLine($"{SimProfile.IncomingDamage}=true");
        SimProfile sim;
        try
        {
            sim = SimProfile.Parse(SimProfile.Parse(text.ToString()).Format());
        }
        catch (FormatException e)
        {
            throw new SimEngineException($"{entry.Hero}'s profile {entry.ProfileName}: {e.Message}", e);
        }
        if (!sim.Profile.Build.Hero.Equals(entry.Hero, StringComparison.OrdinalIgnoreCase))
            throw new SimEngineException($"{entry.Hero}'s profile {entry.ProfileName} is a profile of {sim.Profile.Build.Hero}.");
        return sim;
    }

    private static IEnumerable<string> HeroNames => Catalog.Heroes.Keys.Order(StringComparer.Ordinal);

    private static string? CatalogName(string hero) => Catalog.Heroes.Keys.FirstOrDefault(h => h.Equals(hero, StringComparison.OrdinalIgnoreCase));

    private static string Line(string key, double value) => $"{key}={value.ToString(CultureInfo.InvariantCulture)}";
}
