using System.Text.Json.Serialization;

namespace FellowshipSim.Core.APL.Debugging;

[JsonConverter(typeof(JsonStringEnumConverter<AplStepOutcome>))]
public enum AplStepOutcome
{
    Cast,
    ConditionFalse,
    NoTarget,
    NotReady,
    CastRefused,
    VariableSet,
    VariableKept,
    ListEntered,
    ListRunning,
    TargetSwitched,
    TargetKept,
}
