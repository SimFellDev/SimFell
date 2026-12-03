using FellowshipSim.Core.APL.Debugging;

namespace FellowshipSim.Web;

public sealed record TraceReply(AplFightTrace? Trace, string? Error);
