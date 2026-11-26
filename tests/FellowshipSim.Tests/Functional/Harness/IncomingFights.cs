using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

/// <summary>
/// Monte Carlo sims of Rime casting Frost Bolt with incoming hits, heals and absorbs a test schedules at each fight's start
/// (the first cast): a test enemy's hits through <see cref="SimulationContext.DealDamageTo"/>, a test ability's heals
/// through <see cref="Ability.Heal"/> and <see cref="Ability.HealAmount"/>, and its absorbs through
/// <see cref="SimulationContext.ApplyAbsorb"/>.
/// </summary>
public static class IncomingFights
{
    public static readonly CharacterBuild Build = new() { Hero = "Rime", Stamina = 500, PrimaryStat = 200 };

    public const string Actions = "actions=frost_bolt";

    /// <summary>A heal and absorb of no effect of its own: the source of a test's heals and absorbs.</summary>
    public sealed class TestHeal(Hero owner) : Ability(owner, 901, "Test Heal")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    /// <summary>
    /// A simulator whose fights call <paramref name="schedule"/> at their start with the fight's context and its test
    /// ability. With <paramref name="scripted"/>, the fight's incoming hits and heals have the outcomes of a
    /// <see cref="ScriptedIncomingHits"/> and a <see cref="ScriptedHeals"/> (given to the schedule); without, they roll.
    /// </summary>
    public static MonteCarloSimulator Simulator(Action<SimulationContext, TestHeal, ScriptedIncomingHits?> schedule, bool scripted = true) =>
        new(() =>
        {
            var hero = HeroImporter.Import(Build);
            var heal = new TestHeal(hero);
            SimulationContext? started = null;
            hero.OnCastStarted += (_, _, _) =>
            {
                var ctx = hero.SimContext!;
                if (ReferenceEquals(started, ctx)) return;
                started = ctx;
                ScriptedIncomingHits? hits = null;
                if (scripted)
                {
                    hits = new ScriptedIncomingHits(ctx.Outcomes);
                    ctx.Outcomes = new ScriptedHeals(hits);
                }
                schedule(ctx, heal, hits);
            };
            return hero;
        }, AplParser.ParseScript(Actions));

    /// <summary>An enemy hit of <paramref name="amount"/> on <paramref name="member"/>, magic, with no formula flag: its amount reaches the absorbs whole.</summary>
    public static DamageTaken Hit(SimulationContext ctx, PartyMember member, int id, string name, double amount) =>
        ctx.DealDamageTo(member, new IncomingHit(ctx.AllEnemies[0], id, name, amount, DamageSchool.Magic, EffectCalculationFlags.None));

    /// <summary>
    /// A schedule of rolled hits, heals and absorbs on the hero and on each other member: two enemy abilities, a heal every
    /// 2 s and an absorb every 5 s.
    /// </summary>
    public static void Rolled(SimulationContext ctx, TestHeal heal, ScriptedIncomingHits? _)
    {
        for (int i = 0; i < 60; i++)
        {
            double at = 0.5 + i;
            ctx.Schedule(SimTime.FromSeconds(at), c =>
            {
                foreach (var member in c.Party)
                {
                    Hit(c, member, 11, "Strike", 2500 * c.Outcomes.RollIncomingSpread(0.2, c));
                    if (c.CurrentTime.TotalSeconds % 3 < 1) Hit(c, member, 12, "Blast", 4000 * c.Outcomes.RollIncomingSpread(0.2, c));
                }
            });
            if (i % 2 == 0) ctx.Schedule(SimTime.FromSeconds(at + 0.25), c => heal.Heal(c, c.HeroMember, 8.0));
            if (i % 5 == 0) ctx.Schedule(SimTime.FromSeconds(at + 0.3), c => c.ApplyAbsorb(c.HeroMember, c.Player, 77, 3000, 4, 1.0, heal));
        }
    }
}
