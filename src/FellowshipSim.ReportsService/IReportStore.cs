namespace FellowshipSim.ReportsService;

public interface IReportStore
{
    Task<bool> CreateAsync(string id, byte[] gzip);

    Task DeleteAsync(string id);
}
