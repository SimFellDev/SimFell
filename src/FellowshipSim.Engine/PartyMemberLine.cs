using System.Globalization;
using System.Text;
using PartyRole = FellowshipSim.Core.Domain.Role;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

public sealed record PartyMemberLine(string Name, Role? Role = null, string? Hero = null, double? Stamina = null, double? Armor = null,
    DamageTakenShares? DamageTaken = null, double? Sustain = null, double? PrimaryStat = null, double? CritRating = null,
    double? HasteRating = null, double? ExpertiseRating = null, double? SpiritRating = null)
{
    public const int MaxMembers = 4;

    public const string None = "none";

    public const string RoleKey = "role", HeroKey = "hero", DamageTakenKey = "damage_taken", SustainKey = "sustain";

    public const string DamageTakenRoleProblem = "damage_taken is for a member with role tank";

    public static IReadOnlyList<string> RoleNames { get; } = [.. Enum.GetNames<PartyRole>().Select(n => n.ToLowerInvariant())];

    private static readonly Dictionary<string, (Func<PartyMemberLine, double?> Get, Func<PartyMemberLine, double?, PartyMemberLine> With)> Stats = new()
    {
        [SimcProfile.PrimaryStatKey] = (m => m.PrimaryStat, (m, v) => m with { PrimaryStat = v }),
        [SimcProfile.StaminaKey] = (m => m.Stamina, (m, v) => m with { Stamina = v }),
        [SimcProfile.ArmorKey] = (m => m.Armor, (m, v) => m with { Armor = v }),
        [SimcProfile.CritRatingKey] = (m => m.CritRating, (m, v) => m with { CritRating = v }),
        [SimcProfile.HasteRatingKey] = (m => m.HasteRating, (m, v) => m with { HasteRating = v }),
        [SimcProfile.ExpertiseRatingKey] = (m => m.ExpertiseRating, (m, v) => m with { ExpertiseRating = v }),
        [SimcProfile.SpiritRatingKey] = (m => m.SpiritRating, (m, v) => m with { SpiritRating = v }),
    };

    public static IReadOnlyList<string> Keys { get; } = [RoleKey, HeroKey, .. SimcProfile.StatKeys, DamageTakenKey, SustainKey];

    public static IReadOnlyList<string> MemberOnlyKeys { get; } = [.. Keys.Except(SimcProfile.StatKeys)];

    public PartyMemberSpec Resolve(double heroStamina, double heroArmor, StatBlock? heroStats = null)
    {
        string hero = Hero ?? StandardParty.HeroOf(Role ?? PartyRole.Dps);
        var record = GameHeroData.ByName(hero) ?? throw new ArgumentException($"'{hero}' has no hero record");
        var role = Role ?? record.Role;
        var shares = role == PartyRole.Tank ? DamageTaken ?? TankMemberShares.For(record.Name) : null;
        double sustain = Sustain ?? role switch
        {
            PartyRole.Tank => TankMemberShares.SustainFor(record.Name),
            PartyRole.Dps => DpsMemberDamageTaken.SustainFor(record.Name),
            _ => 1.0,
        };
        return new PartyMemberSpec(Name, role, record.Name, Stamina ?? heroStamina, Armor ?? heroArmor, shares,
            role == PartyRole.Dps ? DpsMemberDamageTaken.For(record.Name) : 1.0, sustain,
            PrimaryStat ?? heroStats?.PrimaryStat ?? 0, CritRating ?? heroStats?.CritRating ?? 0, HasteRating ?? heroStats?.HasteRating ?? 0,
            ExpertiseRating ?? heroStats?.ExpertiseRating ?? 0, SpiritRating ?? heroStats?.SpiritRating ?? 0);
    }

    public static PartyMemberLine Of(PartyMemberSpec spec) => new(spec.Name, spec.Role, spec.Hero, spec.Stamina, spec.Armor, spec.DamageTaken, spec.Sustain,
        spec.PrimaryStat, spec.CritRating, spec.HasteRating, spec.ExpertiseRating, spec.SpiritRating);

    public string Format()
    {
        var s = new StringBuilder(SimProfile.Party).Append('=').Append(Quote(Name)).Append('\n');
        if (Role is { } role) s.Append(RoleKey).Append('=').Append(role.ToString().ToLowerInvariant()).Append('\n');
        if (Hero != null) s.Append(HeroKey).Append('=').Append(Hero).Append('\n');
        foreach (string key in SimcProfile.StatKeys)
        {
            if (Stats[key].Get(this) is { } stat) s.Append(key).Append('=').Append(stat.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
        if (DamageTaken is { } shares) s.Append(DamageTakenKey).Append('=').Append(FormatShares(shares)).Append('\n');
        if (Sustain is { } sustain) s.Append(SustainKey).Append('=').Append(sustain.ToString(CultureInfo.InvariantCulture)).Append('\n');
        return s.ToString();
    }

    public static PartyMemberLine Parse(string value) => ParseHead(value, new HashSet<string>()).Checked();

    public static PartyMemberLine ParseHead(string value, ISet<string> seen)
    {
        var parts = SplitOptions(value);
        string name = Unquote(parts[0]);
        if (name.Length == 0) throw new FormatException("a party member needs a name");
        var member = new PartyMemberLine(name);
        foreach (string option in parts.Skip(1))
        {
            int eq = option.IndexOf('=');
            if (eq <= 0) throw new FormatException($"expected option=value, not '{option}'");
            member = member.With(option[..eq].Trim(), option[(eq + 1)..].Trim(), seen);
        }
        return member;
    }

    public PartyMemberLine With(string key, string value, ISet<string> seen)
    {
        if (!Keys.Contains(key)) throw new FormatException($"'{key}' is not a party member key ({string.Join(", ", Keys)})");
        if (!seen.Add(key)) throw new FormatException($"'{key}' is given twice");
        switch (key)
        {
            case RoleKey:
                int at = RoleNames.ToList().FindIndex(r => r.Equals(value, StringComparison.OrdinalIgnoreCase));
                if (at < 0) throw new FormatException($"'{value}' is not a role ({string.Join(", ", RoleNames)})");
                return this with { Role = Enum.GetValues<PartyRole>()[at] };
            case HeroKey:
                return this with
                {
                    Hero = GameHeroData.ByName(value)?.Name
                           ?? throw new FormatException($"'{value}' is not a hero ({string.Join(", ", GameHeroData.Heroes.Select(h => h.Name))})"),
                };
            case DamageTakenKey: return this with { DamageTaken = ParseShares(value) };
            case SustainKey: return this with { Sustain = NonNegative(value) };
            default: return Stats[key].With(this, NonNegative(value));
        }
    }

    public PartyMemberLine Checked()
    {
        if (DamageTaken == null) return this;
        var role = Role ?? (Hero != null ? GameHeroData.ByName(Hero)!.Role : PartyRole.Dps);
        return role == PartyRole.Tank ? this : throw new FormatException(DamageTakenRoleProblem);
    }

    public static string FormatShares(DamageTakenShares shares) => string.Join('/',
        new[] { shares.PhysicalAutoAttack, shares.Physical, shares.Magic }.Select(n => n.ToString(CultureInfo.InvariantCulture)));

    public static DamageTakenShares ParseShares(string value)
    {
        var parts = value.Split('/');
        if (parts.Length != 3) throw new FormatException($"'{value}' is not three shares <physical auto attack>/<physical>/<magic>");
        return new DamageTakenShares(NonNegative(parts[0].Trim()), NonNegative(parts[1].Trim()), NonNegative(parts[2].Trim()));
    }

    private static double NonNegative(string value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) || !double.IsFinite(n)) throw new FormatException($"'{value}' is not a number");
        return n >= 0 ? n : throw new FormatException($"'{value}' is below 0");
    }

    private static List<string> SplitOptions(string value)
    {
        var parts = new List<string>();
        var part = new StringBuilder();
        bool quoted = false;
        foreach (char c in value)
        {
            if (c == '"') quoted = !quoted;
            if (c == ',' && !quoted)
            {
                parts.Add(part.ToString().Trim());
                part.Clear();
            }
            else part.Append(c);
        }
        parts.Add(part.ToString().Trim());
        return parts;
    }

    private static string Unquote(string value) => value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? value[1..^1] : value;

    private static string Quote(string value) => value.Contains(',') || value.Contains('"') || value != value.Trim() || value == None ? $"\"{value}\"" : value;
}
