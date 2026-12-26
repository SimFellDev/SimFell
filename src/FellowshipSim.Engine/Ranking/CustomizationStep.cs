using FellowshipSim.Core.Customization;

namespace FellowshipSim.Engine.Ranking;

public sealed record CustomizationStep(BuildChange Change, CustomizationDifference Difference, RankRow Before, RankRow After, TreeReroll Reroll, CustomizationCost? Cost);
