using FellowshipSim.Engine.Jobs;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests.Services;

public sealed class VisitorJobsTests
{
    private static readonly Visitor FirstVisitor = new("a1b2", OwnsDataFolder: false);
    private static readonly Visitor SecondVisitor = new("c3d4", OwnsDataFolder: false);

    [Fact]
    public void Two_Tabs_Of_One_Visitor_List_The_Same_Jobs_And_Another_Visitor_Lists_None()
    {
        var queue = new SimJobQueue(new SimJobQueueOptions { MaxConcurrentJobs = 1 });
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var firstTab = new VisitorJobs(queue, FirstVisitor);
        using var secondTab = new VisitorJobs(queue, FirstVisitor);
        using var other = new VisitorJobs(queue, SecondVisitor);
        var heard = new List<string>();
        other.Changed += job => heard.Add(job.Id);

        var job = firstTab.Enqueue(SimJobKind.Sim, "sim", _ => gate.Task);

        Assert.Equal([job.Id], secondTab.List().Select(j => j.Id));
        Assert.Same(job, secondTab.Get(job.Id));
        Assert.Empty(other.List());
        Assert.Null(other.Get(job.Id));
        Assert.False(other.Cancel(job.Id));
        Assert.True(secondTab.Cancel(job.Id));
        Assert.Empty(heard);
    }

    [Fact]
    public void A_Queued_Job_Hears_When_Another_Visitors_Job_Leaves_The_Queue()
    {
        var queue = new SimJobQueue(new SimJobQueueOptions { MaxConcurrentJobs = 1 });
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var firstVisitorJobs = new VisitorJobs(queue, FirstVisitor);
        using var secondVisitorJobs = new VisitorJobs(queue, SecondVisitor);
        firstVisitorJobs.Enqueue(SimJobKind.Sim, "running", _ => gate.Task);
        var secondQueued = secondVisitorJobs.Enqueue(SimJobKind.Sim, "b queued", _ => gate.Task);
        var firstQueued = firstVisitorJobs.Enqueue(SimJobKind.Sim, "a queued", _ => gate.Task);
        var heard = new List<SimJob>();
        firstVisitorJobs.Changed += heard.Add;

        Assert.Equal(1, firstVisitorJobs.JobsAhead(firstQueued));
        secondVisitorJobs.Cancel(secondQueued.Id);

        Assert.Equal([firstQueued], heard);
        Assert.Equal(0, firstVisitorJobs.JobsAhead(firstQueued));
        gate.SetResult(1);
    }
}
