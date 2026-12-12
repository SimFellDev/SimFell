using System.Reflection;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Import;
using GrandMelee = FellowshipSim.Core.Heroes.Helena.Abilities.GrandMelee;
using MartialCommand = FellowshipSim.Core.Heroes.Helena.Talents.MartialCommand;

namespace FellowshipSim.Engine.Replay;

internal static class MemberDamageTakenAuras
{
    public static IReadOnlySet<int> All { get; } = Build();

    private static HashSet<int> Build()
    {
        StatType[] stats = [StatType.IncomingDamageMultiplier, StatType.PhysicalIncomingDamageMultiplier, StatType.MagicalIncomingDamageMultiplier,
            StatType.PhysicalDamageReduction, StatType.MagicDamageReduction, StatType.AoeIncomingDamageMultiplier, StatType.DamageMitigationScale];
        bool Changes(AuraDef aura) => aura.LogId > 0 && aura.Modifiers.Any(m => stats.Contains(m.Type));
        var healers = GameHeroData.Heroes.Where(h => h.Role == Role.Healer).Select(h => h.Name).ToArray();
        var auras = new HashSet<int> { StormShield.Shield.LogId, MartialCommand.PartyBuff.LogId, GrandMelee.FriendlyAura.LogId };
        foreach (var buff in PartyBuffs.All) if (Changes(buff.Aura)) auras.Add(buff.Aura.LogId);
        foreach (var type in typeof(Hero).Assembly.GetTypes())
        {
            var healerClass = type.Namespace is { } typeNamespace && healers.Any(h => typeNamespace.StartsWith($"FellowshipSim.Core.Heroes.{h}"));
            var legendary = type.Namespace == typeof(Core.Customization.Legendaries.Legendary).Namespace;
            if (!healerClass && !legendary) continue;
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType == typeof(AuraDef) && field.GetValue(null) is AuraDef aura && Changes(aura)) auras.Add(aura.LogId);
            }
        }
        return auras;
    }
}
