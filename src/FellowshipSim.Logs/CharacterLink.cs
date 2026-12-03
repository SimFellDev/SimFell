using System.Text.RegularExpressions;

namespace FellowshipSim.Logs;

public sealed partial record CharacterLink(int CharacterId)
{
    public string Url => $"https://www.fellowshiplogs.com/character/id/{CharacterId}";

    public static CharacterLink? TryParse(string text)
    {
        var match = PagePattern().Match(text.Trim());
        return match.Success && int.TryParse(match.Groups[1].Value, out int id) ? new CharacterLink(id) : null;
    }

    [GeneratedRegex(@"^(?:https?://)?(?:www\.)?fellowshiplogs\.com/character/id/(\d+)/?(?:[?#].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex PagePattern();
}
