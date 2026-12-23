namespace FellowshipSim.ReportsService;

public interface IServiceSwitches
{
    Task SetApiAsync(bool open);

    Task SetDistributionAsync(bool open);

    Task<bool> IsDistributionOpenAsync();

    Task<bool> IsFloodedAsync();
}
