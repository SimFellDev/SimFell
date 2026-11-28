using System.Reflection;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Import;
using GrandMelee = FellowshipSim.Core.Heroes.Helena.Abilities.GrandMelee;
using MartialCommand = FellowshipSim.Core.Heroes.Helena.Talents.MartialCommand;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The log IDs of the auras a healer's sim puts on a party member from a source of its own, so a member's measured terms
/// leave out the hits under them: Storm Shield, Martial Command's party buff and Grand Melee's friendly aura (the tank
/// member's effects and the affix), every party buff of <see cref="PartyBuffs"/> that changes the damage a member takes, and
/// every aura of a healer hero's classes and of the legendaries that does.
/// </summary>
internal static class MemberDamageTakenAuras
{
    public static IReadOnlySet<int> All { get; } = Build();

    private static HashSet<int> Build()
    {
        StatType[] stats = [StatType.IncomingDamageMultiplier, StatType.PhysicalIncomingDamageMultiplier, StatType.MagicalIncomingDamageMultiplier,
            StatType.PhysicalDamageReduction, StatType.MagicDamageReduction, StatType.AoeIncomingDamageMultiplier, StatType.DamageMitigationScale];
        bool Changes(AuraDef aura) => aura.LogId > 0 && aura.Modifiers.Any(m => stats.Contains(m.Type));
        var healers = GameHeroData.Heroes.Where(h => h.Role == Role.Healer).Select(h => h.Name).ToHashSet();
        var auras = new HashSet<int> { StormShield.Shield.LogId, MartialCommand.PartyBuff.LogId, GrandMelee.FriendlyAura.LogId };
        foreach (var buff in PartyBuffs.All) if (Changes(buff.Aura)) auras.Add(buff.Aura.LogId);
        foreach (var type in typeof(Hero).Assembly.GetTypes())
        {
            bool healerClass = type.Namespace is { } ns && healers.Any(h => ns.StartsWith($"FellowshipSim.Core.Heroes.{h}"));
            bool legendary = type.Namespace == "FellowshipSim.Core.Customization.Legendaries";
            if (!healerClass && !legendary) continue;
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType == typeof(AuraDef) && field.GetValue(null) is AuraDef aura && Changes(aura)) auras.Add(aura.LogId);
            }
        }
        return auras;
    }
}
