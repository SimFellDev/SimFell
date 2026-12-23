using System.Net;
using System.Text.Json;
using FellowshipSim.ReportContracts;

namespace FellowshipSim.ReportsService;

public sealed class ReportLibrary(IReportIndex index, IReportStore store, UserLimits limits, TimeProvider clock)
{
    private const int RetentionDays = 90;

    private static readonly TimeSpan Retention = TimeSpan.FromDays(RetentionDays);

    public async Task<OnlineReportList<JsonElement>> ListAsync(long userId)
    {
        var oldest = clock.GetUtcNow().UtcDateTime - Retention;
        var reports = await index.ListAsync(userId);
        return new OnlineReportList<JsonElement>([.. reports.Where(report => report.SavedAt > oldest).OrderByDescending(report => report.SavedAt)]);
    }

    public async Task SaveAsync(long userId, string id, UploadedReport upload)
    {
        var now = clock.GetUtcNow();
        var added = await index.AddAsync(userId, new OnlineReport<JsonElement>(id, now.UtcDateTime, false, upload.Title, upload.Summary), now + Retention);
        if (!await store.CreateAsync(id, upload.Gzip) && added)
        {
            await index.RemoveAsync(userId, id);
            throw new RequestException(HttpStatusCode.Conflict, "Another report has this ID.");
        }
        var oldest = (await ListAsync(userId)).Reports.Where(report => !report.Favorite).Skip(limits.Reports);
        await Task.WhenAll(oldest.Select(report => RemoveAsync(userId, report.Id)));
    }

    public async Task<OnlineReport<JsonElement>> EditAsync(long userId, string id, OnlineReportEdit edit)
    {
        var reports = (await ListAsync(userId)).Reports;
        var report = reports.FirstOrDefault(saved => saved.Id == id) ?? throw NotYours();
        if (edit.Favorite == true && !report.Favorite && reports.Count(saved => saved.Favorite) >= limits.Favorites)
        {
            throw new RequestException(HttpStatusCode.Conflict, $"You have {limits.Favorites} favourites, the most you can keep.");
        }
        return await index.EditAsync(userId, id, edit) ?? throw NotYours();
    }

    public async Task DeleteAsync(long userId, string id)
    {
        if ((await ListAsync(userId)).Reports.All(saved => saved.Id != id)) throw NotYours();
        await RemoveAsync(userId, id);
    }

    private static RequestException NotYours() => new(HttpStatusCode.NotFound, "You have no report with this ID.");

    private async Task RemoveAsync(long userId, string id)
    {
        await store.DeleteAsync(id);
        await index.RemoveAsync(userId, id);
    }
}
