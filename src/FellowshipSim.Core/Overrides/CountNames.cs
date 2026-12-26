using System;
using System.Text.RegularExpressions;

namespace FellowshipSim.Core.Overrides;

internal static class CountNames
{
    private const string Per = "Per";

    private const string Minute = "Minute";

    private const string WordStart = "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])";

    private static readonly string[] Counts =
    [
        "Arrows", "Attacks", "Boomshrooms", "Bounces", "Buckets", "Casts", "Charge", "Charges", "Clones", "Comets", "Count", "Crits", "Enemies",
        "Feathers", "Flutterflies", "Frogs", "Hits", "Minions", "Num", "Number", "Orbs", "Procs", "Projectiles", "Pulses", "Punches", "Rank",
        "Ricochets", "Spins", "Spreads", "Stack", "Stacks", "Stones", "Strikes", "Swallows", "Target", "Targets", "Ticks", "Toads", "Turrets", "Volleys",
    ];

    private static readonly string[] Qualifiers =
    [
        "Activation", "Alive", "Ally", "Amount", "Applied", "At", "Beckoned", "Cap", "Consume", "Consumed", "Damage", "Falloff", "For", "From", "Granted",
        "Limit", "Needed", "Proc", "Scale", "Scaling", "Spawned", "Striking", "Threshhold", "Threshold", "To", "Trice", "Twice",
    ];

    private static readonly string[] Distances = ["Around", "Between", "From"];

    private static readonly string[] CountsOfOneRecord =
    [
        "ColdSnap.OrbGain", "DeepRend.IncreasedDropAmountNewAmount", "LightsOath.TalentCost", "Sylvie.HeroMaxResourcesTertiary",
        "Uchronia.ResourceToFreeSpenderResourceThreshold", "Xavian.HeroMaxResources",
    ];

    public static bool IsCount(string record, string name) => Has(CountsOfOneRecord, $"{record}.{name}") || EndsWithCount(name);

    private static bool EndsWithCount(string name)
    {
        var words = Regex.Split(name, WordStart);
        var per = Array.LastIndexOf(words, Per);
        var last = (per > 0 && per + 1 < words.Length && words[per + 1] != Minute ? per : words.Length) - 1;
        while (last > 0 && Has(Qualifiers, words[last])) last--;
        return Has(Counts, words[last]) && !(last > 0 && Has(Distances, words[last - 1]));
    }

    private static bool Has(string[] list, string word) => Array.IndexOf(list, word) >= 0;
}
