using System.Collections.Concurrent;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Import;

public static class LogIcons
{
    private static readonly ConcurrentDictionary<int, string?> LogIdIcons = new();

    public static string? UrlOf(int logId) => LogIdIcons.GetOrAdd(logId, IconOf);

    public static string? Url(int logId, string name) => UrlOf(logId) ?? GameIcons.Names.GetValueOrDefault(name);

    private static string? IconOf(int logId) => logId switch
    {
        >= LogIds.AugmentationOffset => Catalog.CreateAugmentation(logId - LogIds.AugmentationOffset, 1)?.Icon
                                        ?? GameIcons.Augmentations.GetValueOrDefault(logId - LogIds.AugmentationOffset),
        >= LogIds.TalentOffset => Catalog.CreateTalent(logId - LogIds.TalentOffset)?.Icon ?? GameIcons.Talents.GetValueOrDefault(logId - LogIds.TalentOffset),
        >= LogIds.EffectOffset => GameIcons.Effects.GetValueOrDefault(logId - LogIds.EffectOffset),
        > 0 => GameIcons.Abilities.GetValueOrDefault(logId),
        _ => null,
    };
}
