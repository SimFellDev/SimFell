namespace FellowshipSim.Core.APL.Debugging;

internal interface IAplDecisionTrace
{
    void Variable(BoundAplVariable step, SimulationContext ctx, bool holds);

    void VariableSet(BoundAplVariable step, SimulationContext ctx);

    void ListAction(BoundAplListAction step, SimulationContext ctx, AplStepOutcome outcome);

    void ListEnded();

    void SwitchTarget(BoundAplSwitchTarget step, SimulationContext ctx);

    void Action(BoundAplAction step, SimulationContext ctx, bool canExecute);

    void Cast(CastAttempt attempt);
}
