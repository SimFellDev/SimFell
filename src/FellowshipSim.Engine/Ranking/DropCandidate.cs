using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record DropCandidate(int Id, GearItem Item, ItemDrop Drop, GearSlot Slot, GearItem? Replaced, BuildChange Change);
