using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>A hero's auras on party members (<see cref="Hero.MemberAuras"/>): applied by the ability in a sim, by the log in a replay.</summary>
public class MemberAuraTests
{
    private static readonly AuraDef Haven = AuraDef.Effect("Test Haven", 2269, 15.0, modifiers: StatModifier.More(StatType.IncomingHealMultiplier, 1.4));
    private static readonly AuraDef Other = AuraDef.Effect("Test Ward", 1484, 12.0);

    private sealed class HavenHero : Hero
    {
        public override GameHeroRecord Record => GameHeroData.ByName("Sylvie")!;
        public override IReadOnlyList<TalentSlot> TalentTreeSlots => [];
        public override MainStat MainStat => MainStat.Intellect;
        public override IReadOnlyList<AuraDef> MemberAuras => [Haven];
        public override void Initialize() { }
        public override void ResetForIteration() => ResetCombatState();
    }

    private static (SimulationContext Ctx, HavenHero Hero, PartyMember Tank) Fight()
    {
        var hero = new HavenHero();
        var ctx = new SimulationContext(hero);
        ctx.MakeParty([new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700)]);
        return (ctx, hero, ctx.Party[1]);
    }

    [Fact]
    public void In_A_Sim_The_Ability_Applies_A_Member_Aura()
    {
        var (ctx, hero, tank) = Fight();
        Assert.True(hero.ApplyMemberAura(tank, Haven, ctx.CurrentTime));
        Assert.True(tank.Actor.Auras.HasAura(Haven, ctx.CurrentTime));
        Assert.Equal(1.4, ctx.MemberStat(tank, StatType.IncomingHealMultiplier), 9);
    }

    [Fact]
    public void In_A_Replay_The_Log_Gives_A_Member_Aura_And_The_Ability_Gives_Only_The_Others()
    {
        var (ctx, hero, tank) = Fight();
        hero.FollowsLog = true;
        Assert.False(hero.ApplyMemberAura(tank, Haven, ctx.CurrentTime));
        Assert.False(tank.Actor.Auras.HasAura(Haven, ctx.CurrentTime));
        Assert.True(hero.ApplyMemberAura(tank, Other, ctx.CurrentTime));
        Assert.True(tank.Actor.Auras.HasAura(Other, ctx.CurrentTime));
    }
}
