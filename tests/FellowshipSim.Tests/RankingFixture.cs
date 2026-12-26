using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public static class RankingFixture
{
    public static SimcProfile Profile(string hero) =>
        SimcProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", $"winter-reset_{hero.ToLowerInvariant()}.simc")) with
        {
            ActionList = DefaultActionLists.Read(hero, DefaultActionLists.Names(hero)[0])!,
        };

    public static BuildChange Tempers(CharacterBuild build, Func<GearPiece, int> tempers) =>
        new(Gear: [.. build.Gear.Select(p => p with { Tempers = Math.Min(p.Tempers, tempers(p)) })]);

    public static RankRequest Request(string hero, int candidates, double seconds = 20, int threads = 4, RankFocus? focus = null)
    {
        var profile = Profile(hero);
        var random = new Random(7);
        IReadOnlyList<RankStage> stages = [new(3, 300, 4), new(1, 1000, 2), new(0.5, 1500, int.MaxValue)];
        var settings = new SimSettings(100, seconds, DegreeOfParallelism: threads, Seed: 1);
        return new RankRequest(profile, settings,
            [.. Enumerable.Range(1, candidates).Select(id => new RankCandidate(id, Tempers(profile.Build, _ => random.Next(9))))],
            new RankOptions(stages, focus ?? RankFocus.DefaultOf(hero, settings), FullResults: 2));
    }
}
