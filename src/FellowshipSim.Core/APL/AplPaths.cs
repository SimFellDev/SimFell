using System.Text.RegularExpressions;

namespace FellowshipSim.Core.APL;

public static partial class AplPaths
{
    private const string OldEventPrefix = "raid_event.";
    private const string EventPrefix = "dungeon_event.";
    private const string OldFightRemains = "fight_remains";
    private const string FightRemains = "dungeon_event.fight.remains";

    public static string Migrate(string path) =>
        path.StartsWith(OldEventPrefix, StringComparison.Ordinal) ? EventPrefix + path[OldEventPrefix.Length..]
        : path == OldFightRemains ? FightRemains
        : path;

    public static string MigrateText(string text) => OldName().Replace(text, m => m.Value.StartsWith('r') ? EventPrefix : FightRemains);

    [GeneratedRegex(@"(?<![\w.])(?:raid_event\.|fight_remains(?![\w.]))", RegexOptions.CultureInvariant)]
    private static partial Regex OldName();
}
