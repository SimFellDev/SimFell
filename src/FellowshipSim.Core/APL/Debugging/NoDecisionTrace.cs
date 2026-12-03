namespace FellowshipSim.Core.APL.Debugging;

internal readonly struct NoDecisionTrace : IAplDecisionTrace
{
    public void Variable(BoundAplVariable step, SimulationContext ctx, bool holds) { }
    public void VariableSet(BoundAplVariable step, SimulationContext ctx) { }
    public void ListAction(BoundAplListAction step, SimulationContext ctx, AplStepOutcome outcome) { }
    public void ListEnded() { }
    public void SwitchTarget(BoundAplSwitchTarget step, SimulationContext ctx) { }
    public void Action(BoundAplAction step, SimulationContext ctx, bool canExecute) { }
    public void Cast(CastAttempt attempt) { }
}
