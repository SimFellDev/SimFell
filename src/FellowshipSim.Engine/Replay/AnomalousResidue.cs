using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Dungeons.Affixes;

namespace FellowshipSim.Engine.Replay;

public static class AnomalousResidue
{
    public const double PowerPerStack = AnomalousOrbs.Constants.AnomalousResidueAdditionalGemPowerPerStack;

    public static readonly IReadOnlyDictionary<int, GemColor> ColourByLogId =
        AnomalousOrbs.Residue.ToDictionary(r => r.Value.LogId, r => r.Key);
}
