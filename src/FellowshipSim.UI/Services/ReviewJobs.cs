using FellowshipSim.Engine;
using FellowshipSim.Engine.Jobs;
using FellowshipSim.Logs;
using Microsoft.Extensions.Logging;

namespace FellowshipSim.UI.Services;

public sealed class ReviewJobs(SimJobQueue queue, ReplayLibrary library, VisitorReviews reviews, IFightReviewer reviewer,
    ILogger<ReviewJobs> log)
{
    public SimJob Start(Visitor visitor, string reportCode, int fightId, int playerId)
    {
        var target = new ReviewTarget(reportCode, fightId, playerId);
        return queue.Enqueue(visitor.Id, SimJobKind.Review, $"Review of {reportCode} fight {fightId}, player {playerId}", async context =>
        {
            try
            {
                var review = await reviewer.ReviewAsync(reportCode, fightId, playerId, context);
                library.Save(review);
                await reviews.AddAsync(visitor, review.Summary, CancellationToken.None);
                return review.Summary;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                log.LogError(exception, "Replay review of {Report} fight {Fight} player {Player} failed", reportCode, fightId, playerId);
                throw;
            }
        }, target);
    }
}
