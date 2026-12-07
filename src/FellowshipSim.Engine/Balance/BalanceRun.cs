namespace FellowshipSim.Engine.Balance;

public static class BalanceRun
{
    public static Task<BalanceReport> RunAsync(ISimEngine engine, BalancePlan plan, IProgress<BalanceProgress>? progress = null,
        CancellationToken ct = default) =>
        throw new NotImplementedException();
}
