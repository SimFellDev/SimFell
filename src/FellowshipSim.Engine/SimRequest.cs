using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

public sealed record SimRequest(SimcProfile Profile, SimSettings Settings);
