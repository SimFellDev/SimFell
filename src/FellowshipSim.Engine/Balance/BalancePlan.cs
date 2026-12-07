namespace FellowshipSim.Engine.Balance;

public sealed record BalancePlan(BalanceSettings Settings, IReadOnlyList<BalanceEntry> Entries)
{
    public static BalancePlan For(BalanceSettings settings, IReadOnlyList<BalanceEntry>? replacements = null) =>
        throw new NotImplementedException();

    public SimProfile SimProfileOf(BalanceEntry entry) => throw new NotImplementedException();
}
