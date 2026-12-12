using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed class VisitorReviews(ReplayLibrary library, IBlobStore store)
{
    public Task AddAsync(Visitor visitor, ReviewSummary review, CancellationToken ct = default) =>
        visitor.OwnsDataFolder ? Task.CompletedTask : store.WriteAsync(KeyOf(visitor, review.Id), review.Id, ct);

    public async Task<IReadOnlyList<ReviewSummary>> ListAsync(Visitor visitor, CancellationToken ct = default)
    {
        if (visitor.OwnsDataFolder) return library.ListReviews();
        return (await store.ListAsync(visitor.Key(DataFolderNames.ReviewsFolder), ct))
            .Select(key => library.GetReview(key[(key.LastIndexOf('/') + 1)..]))
            .OfType<ReviewSummary>()
            .OrderByDescending(r => r.CreatedAt)
            .ToList();
    }

    public async Task<bool> HasAsync(Visitor visitor, string reviewId, CancellationToken ct = default) =>
        visitor.OwnsDataFolder || DiskBlobStore.IsSegment(reviewId) && await store.ReadAsync(KeyOf(visitor, reviewId), ct) != null;

    private static string KeyOf(Visitor visitor, string reviewId) => visitor.Key($"{DataFolderNames.ReviewsFolder}/{reviewId}");
}
