using System.Globalization;
using System.Text;
using PartyRole = FellowshipSim.Core.Domain.Role;
using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

/// <summary>
/// A <c>party_member=</c> line of a sim's profile: a member of the party other than the hero, with the name and the keys of
/// <see cref="SimProfile.PartyKeys"/> in the pattern of a dungeon's enemy group line.
/// <code>
/// party_member=Gwen,role=tank,hero=Helena,stamina=1200,armor=900
/// party_member=Tom,role=healer
/// party_member=Ada,hero=Rime
/// </code>
/// A key the line leaves out is its default: <c>role</c> is the role of the member's hero, <c>hero</c> is the role's
/// <see cref="StandardParty.HeroOf"/>, a member with neither is <see cref="Role.Dps"/>, and <c>stamina</c> and <c>armor</c> are
/// the simulated hero's (<see cref="Resolve"/>). A member with role tank has <c>damage_taken=&lt;physical auto
/// attack&gt;/&lt;physical&gt;/&lt;magic&gt;</c>, its shares of the enemies' hits (<see cref="DamageTakenShares"/>), by default
/// its hero's <see cref="TankMemberShares"/>; the key on another member is a problem of its line. A member with role tank
/// has <c>weapon=&lt;weapon&gt;</c>, its weapon by the name of a <c>.simc</c> profile's <c>weapon</c> line
/// (<c>weapon=darkfrost_arms</c>, the weapon of Al'zerac's Shackle), which with its hero gives its effects on the enemies (<see cref="TankMemberEffects"/>);
/// the key on another member is a problem of its line. A name with a comma is quoted. <c>party_member=none</c> is a party of the hero
/// alone, and <see cref="SimProfile.Parse"/> reads it as a profile with an empty <see cref="SimSettings.Party"/>.
/// </summary>
public sealed record PartyMemberLine(string Name, Role? Role = null, string? Hero = null, double? Stamina = null, double? Armor = null,
    DamageTakenShares? DamageTaken = null, int? WeaponAbilityId = null)
{
    /// <summary>The most members besides the hero in a party.</summary>
    public const int MaxMembers = 4;

    /// <summary>The value of the one line of a party of the hero alone.</summary>
    public const string None = "none";

    public const string RoleKey = "role", HeroKey = "hero", StaminaKey = "stamina", ArmorKey = "armor", DamageTakenKey = "damage_taken",
        WeaponKey = "weapon";

    /// <summary>The problem of a <c>damage_taken</c> key on a member whose role is not tank.</summary>
    public const string DamageTakenRoleProblem = "damage_taken is for a member with role tank";

    /// <summary>The problem of a <c>weapon</c> key on a member whose role is not tank.</summary>
    public const string WeaponRoleProblem = "weapon is for a member with role tank";

    /// <summary>The words of the <c>role</c> key: each <see cref="Domain.Role"/> in lower case.</summary>
    public static IReadOnlyList<string> RoleNames { get; } = [.. Enum.GetNames<PartyRole>().Select(n => n.ToLowerInvariant())];

    /// <summary>
    /// The line's member with every default filled in, the hero's Stamina and Armor being <paramref name="heroStamina"/> and
    /// <paramref name="heroArmor"/>. A member with role tank has <see cref="DamageTaken"/>, by default the
    /// <see cref="TankMemberShares"/> of its hero; a member with role DPS has the <see cref="DpsMemberDamageTaken"/> share of its hero.
    /// </summary>
    public PartyMemberSpec Resolve(double heroStamina, double heroArmor)
    {
        string hero = Hero ?? StandardParty.HeroOf(Role ?? PartyRole.Dps);
        var record = GameHeroData.ByName(hero) ?? throw new ArgumentException($"'{hero}' has no hero record");
        var role = Role ?? record.Role;
        var shares = role == PartyRole.Tank ? DamageTaken ?? TankMemberShares.For(record.Name) : null;
        return new PartyMemberSpec(Name, role, record.Name, Stamina ?? heroStamina, Armor ?? heroArmor, shares,
            role == PartyRole.Tank ? WeaponAbilityId ?? 0 : 0, role == PartyRole.Dps ? DpsMemberDamageTaken.For(record.Name) : 1.0);
    }

    /// <summary>The line of <paramref name="spec"/>, with every key written (<c>weapon</c> for a member with a weapon).</summary>
    public static PartyMemberLine Of(PartyMemberSpec spec) => new(spec.Name, spec.Role, spec.Hero, spec.Stamina, spec.Armor, spec.DamageTaken,
        spec.WeaponAbilityId != 0 ? spec.WeaponAbilityId : null);

    /// <summary>The <c>weapon</c> name of weapon ability <paramref name="weaponAbilityId"/>, as a <c>.simc</c> profile's <c>weapon</c> line has it.</summary>
    public static string WeaponName(int weaponAbilityId) => AplNames.Slug(Catalog.CreateWeapon(weaponAbilityId)?.Name
        ?? GameHeroData.WeaponAbilityNames.GetValueOrDefault(weaponAbilityId)
        ?? throw new ArgumentException($"weapon ability {weaponAbilityId} has no name"));

    /// <summary>The weapon ability of a <c>weapon</c> name; a <see cref="FormatException"/> for a name of no weapon.</summary>
    public static int ParseWeapon(string name) =>
        Catalog.AllWeapons.FirstOrDefault(w => AplNames.Slug(w.Name) == name)?.WeaponAbilityId
        ?? GameHeroData.WeaponAbilityNames.Where(w => AplNames.Slug(w.Value) == name).Select(w => (int?)w.Key).FirstOrDefault()
        ?? throw new FormatException($"no weapon '{name}'");

    /// <summary>The line's text: <c>party_member=</c> and the value.</summary>
    public string Format()
    {
        var s = new StringBuilder(SimProfile.Party).Append('=').Append(Quote(Name));
        if (Role is { } role) s.Append(',').Append(RoleKey).Append('=').Append(role.ToString().ToLowerInvariant());
        if (Hero != null) s.Append(',').Append(HeroKey).Append('=').Append(Hero);
        if (Stamina is { } stamina) s.Append(',').Append(StaminaKey).Append('=').Append(stamina.ToString(CultureInfo.InvariantCulture));
        if (Armor is { } armor) s.Append(',').Append(ArmorKey).Append('=').Append(armor.ToString(CultureInfo.InvariantCulture));
        if (DamageTaken is { } shares) s.Append(',').Append(DamageTakenKey).Append('=').Append(FormatShares(shares));
        if (WeaponAbilityId is { } weapon) s.Append(',').Append(WeaponKey).Append('=').Append(WeaponName(weapon));
        return s.ToString();
    }

    /// <summary>The line of the value after <c>party_member=</c>; a <see cref="FormatException"/> names the problem. Not for <see cref="None"/>.</summary>
    public static PartyMemberLine Parse(string value)
    {
        var parts = SplitOptions(value);
        string name = Unquote(parts[0]);
        if (name.Length == 0) throw new FormatException("a party member needs a name");
        Role? role = null;
        string? hero = null;
        double? stamina = null, armor = null;
        DamageTakenShares? shares = null;
        int? weapon = null;
        var seen = new HashSet<string>();
        foreach (string option in parts.Skip(1))
        {
            int eq = option.IndexOf('=');
            if (eq <= 0) throw new FormatException($"expected option=value, not '{option}'");
            string key = option[..eq].Trim();
            string v = option[(eq + 1)..].Trim();
            if (!SimProfile.PartyKeys.Contains(key)) throw new FormatException($"'{key}' is not a party member key ({string.Join(", ", SimProfile.PartyKeys)})");
            if (!seen.Add(key)) throw new FormatException($"'{key}' is given twice");
            switch (key)
            {
                case RoleKey:
                    int at = RoleNames.ToList().FindIndex(r => r.Equals(v, StringComparison.OrdinalIgnoreCase));
                    if (at < 0) throw new FormatException($"'{v}' is not a role ({string.Join(", ", RoleNames)})");
                    role = Enum.GetValues<PartyRole>()[at];
                    break;
                case HeroKey:
                    hero = GameHeroData.ByName(v)?.Name
                        ?? throw new FormatException($"'{v}' is not a hero ({string.Join(", ", GameHeroData.Heroes.Select(h => h.Name))})");
                    break;
                case StaminaKey: stamina = NonNegative(v); break;
                case DamageTakenKey: shares = ParseShares(v); break;
                case WeaponKey: weapon = ParseWeapon(v); break;
                default: armor = NonNegative(v); break;
            }
        }
        var resolved = role ?? (hero != null ? GameHeroData.ByName(hero)!.Role : PartyRole.Dps);
        if (shares != null && resolved != PartyRole.Tank) throw new FormatException(DamageTakenRoleProblem);
        if (weapon != null && resolved != PartyRole.Tank) throw new FormatException(WeaponRoleProblem);
        return new PartyMemberLine(name, role, hero, stamina, armor, shares, weapon);
    }

    /// <summary>The text of <paramref name="shares"/>: <c>&lt;physical auto attack&gt;/&lt;physical&gt;/&lt;magic&gt;</c>.</summary>
    public static string FormatShares(DamageTakenShares shares) => string.Join('/',
        new[] { shares.PhysicalAutoAttack, shares.Physical, shares.Magic }.Select(n => n.ToString(CultureInfo.InvariantCulture)));

    /// <summary>The shares of a <c>damage_taken</c> value: three numbers of 0 or more, split by <c>/</c>.</summary>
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
