using FellowshipSim.Engine.Jobs;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Shell;

public sealed class FollowedReviews
{
    private readonly HashSet<string> _jobIds = [];
    private readonly Lock _lock = new();

    public void Follow(SimJob job)
    {
        lock (_lock) _jobIds.Add(job.Id);
    }

    public bool TakeDone(SimJob job, out ReviewSummary review)
    {
        review = null!;
        if (job is not { Status: SimJobStatus.Done, Result: ReviewSummary done }) return false;
        lock (_lock)
        {
            if (!_jobIds.Remove(job.Id)) return false;
        }
        review = done;
        return true;
    }

    public void Forget(SimJob job)
    {
        if (!job.IsFinished) return;
        lock (_lock) _jobIds.Remove(job.Id);
    }
}
