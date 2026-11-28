using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// Free dice's members of an area heal (<see cref="FreeDiceOutcomeSource.SelectMembers"/>): the members the log's heals of
/// the ID name within <see cref="ReplayOptions.HealMatchSeconds"/>, and a sim's draw with no log heal of the ID then.
/// </summary>
public class FreeDiceMemberTests
{
    private const int PlayerId = 1;
    private const int HealId = 7;

    private static (FreeDiceOutcomeSource Dice, SimulationContext Ctx) Replay(params LogHeal[] heals)
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Vigour", PrimaryStat = 1000 });
        var ctx = new SimulationContext(hero);
        var rime = GameHeroData.ByName("Rime")!;
        ctx.MakeParty(Enumerable.Range(0, 3).Select(i => new PartyMemberSpec($"Member {i}", rime.Role, rime.Name, 1000, 0)));
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        var script = new ReplayScript { Player = new ReplayPlayer { Id = PlayerId, Hero = "Vigour" } };
        script.Observations.Heals.AddRange(heals);
        var dice = new FreeDiceOutcomeSource(script, new SimulationRng(1), new ReplayOptions())
        {
            // Actor IDs 1 to 4: the hero, then the three members.
            MemberIds = ctx.Party.Select((m, i) => (Member: m, Id: PlayerId + i))
                .ToDictionary(p => p.Member, p => p.Id, (IEqualityComparer<PartyMember>)ReferenceEqualityComparer.Instance),
        };
        ctx.Outcomes = dice;
        return (dice, ctx);
    }

    private static LogHeal Heal(double time, int target) => new() { Time = time, AbilityId = HealId, Source = PlayerId, Target = target };

    [Fact]
    public void The_Members_Are_The_Logs_With_Log_Heals_Of_The_ID_Now()
    {
        var (dice, ctx) = Replay(Heal(1.05, 2), Heal(0.95, 4), Heal(3.0, 3));
        ctx.RunUntil(SimTime.FromSeconds(1.0));

        var members = dice.SelectMembers(HealId, ctx.Party, 1, ctx);

        Assert.Equal([ctx.Party[1], ctx.Party[3]], members);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Members_Are_A_Sims_Draw_With_No_Log_Heal_Of_The_ID_Now(bool laterHeal)
    {
        var (dice, ctx) = laterHeal ? Replay(Heal(3.0, 2)) : Replay();
        ctx.RunUntil(SimTime.FromSeconds(1.0));

        ctx.PartyRng.Seed(5);
        var members = dice.SelectMembers(HealId, ctx.Party, 1.5, ctx);
        ctx.PartyRng.Seed(5);
        var draw = MemberRolls.Select(ctx.PartyRng, ctx.Party, 1.5);

        Assert.Equal(draw, members);
        Assert.InRange(members.Count, 1, 2);
    }
}
