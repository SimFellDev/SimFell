using System.Globalization;
using FellowshipSim.Core.APL.Debugging;

namespace FellowshipSim.UI.Debugger;

public static class AplValues
{
    public static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    public static string Seconds(double seconds) => seconds.ToString("0.000", CultureInfo.InvariantCulture) + " s";

    public static string Of(AplNodeTrace node) => node.Truth ? (node.Value != 0 ? "true" : "false") : Number(node.Value);

    public static string Outcome(AplStepTrace step) => step.Outcome switch
    {
        AplStepOutcome.Cast => "Cast",
        AplStepOutcome.ConditionFalse => "Condition false",
        AplStepOutcome.NoTarget => "No target",
        AplStepOutcome.NotReady => "Not ready",
        AplStepOutcome.CastRefused => "Cast refused",
        AplStepOutcome.VariableSet => $"Set to {Number(step.Value ?? 0)}",
        AplStepOutcome.VariableKept => $"Kept {Number(step.Value ?? 0)}",
        AplStepOutcome.ListEntered => "Entered",
        AplStepOutcome.ListRunning => "Already running",
        AplStepOutcome.TargetSwitched => $"Target switched to {step.Target}",
        AplStepOutcome.TargetKept => "Target kept",
        _ => step.Outcome.ToString(),
    };
}
