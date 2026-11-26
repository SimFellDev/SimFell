using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

/// <summary>
/// Monte Carlo sims of a tank (Helena, role <see cref="Role.Tank"/>) casting Shield Slam with <c>incoming_damage=true</c>:
/// the fight's external healing rule (<see cref="ExternalHealing"/>) is on, and a test schedules the hits, heals and absorbs at
/// each fight's start (the first cast), as <see cref="IncomingFights"/> does. Each training dummy's creature is
/// <see cref="NoCreature"/>, so no enemy acts and no Tanking Dummy slaps the hero: the fight's hits are the test's alone.
/// </summary>
public static class TankFights
{
    public const string Actions = "actions=shield_slam";

    /// <summary>A creature ID with no creature: a training dummy that casts nothing.</summary>
    public const int NoCreature = int.MaxValue;

    /// <summary>A Helena build of <paramref name="maxHealth"/> max health (<see cref="CharacterBuild.MaxHealth"/>).</summary>
    public static CharacterBuild Build(double maxHealth) => new() { Hero = "Helena", Stamina = 500, PrimaryStat = 200, MaxHealth = maxHealth };

    /// <summary>The fight of a tank's sim: incoming damage, no enemy action, restores <paramref name="interval"/> seconds after their hits.</summary>
    public static FightOptions Options(double interval = ExternalHealing.DefaultInterval, bool deaths = true) =>
        new() { IncomingDamage = true, Enemy = NoCreature, ExternalHealingInterval = interval, Deaths = deaths };

    /// <summary>
    /// A simulator of a tank of <paramref name="maxHealth"/> whose fights call <paramref name="schedule"/> at their start with
    /// the fight's context and its test ability. With <paramref name="scripted"/>, the fight's incoming hits and heals have
    /// the outcomes of a <see cref="ScriptedIncomingHits"/> and a <see cref="ScriptedHeals"/>; without, they roll.
    /// </summary>
    public static MonteCarloSimulator Simulator(double maxHealth, Action<SimulationContext, IncomingFights.TestHeal, ScriptedIncomingHits?> schedule,
        bool scripted = true) =>
        new(() =>
        {
            var hero = HeroImporter.Import(Build(maxHealth));
            // The hits are the test's alone, whole: the tank's own passive, Toughness's reduction and Shield Slam's Lingering
            // Concussion are off.
            hero.FightBegun += _ => hero.Auras.Remove(TankReducedIncomingDamage.Aura, SimTime.Zero);
            hero.OnCastCompleted += (_, _, now) =>
            {
                hero.Resources.Get(Core.Heroes.Helena.Helena.Toughness).Current = 0;
                foreach (var enemy in hero.SimContext!.AllEnemies) enemy.Auras.Remove(Core.Heroes.Helena.Abilities.ShieldSlam.LingeringConcussion, now);
            };
            var heal = new IncomingFights.TestHeal(hero);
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

    /// <summary>
    /// A schedule of rolled hits and heals on the tank: Strike each second and Blast each 3 s, each of a share of
    /// <paramref name="maxHealth"/> with a spread, and a heal each 4 s.
    /// </summary>
    public static Action<SimulationContext, IncomingFights.TestHeal, ScriptedIncomingHits?> Rolled(double maxHealth) => (ctx, heal, _) =>
    {
        for (int i = 0; i < 60; i++)
        {
            double at = 0.5 + i;
            ctx.ScheduleAt(SimTime.FromSeconds(at), c =>
            {
                IncomingFights.Hit(c, c.HeroMember, 11, "Strike", maxHealth * 0.3 * c.Outcomes.RollIncomingSpread(0.6, c));
                if (c.CurrentTime.TotalSeconds % 3 < 1) IncomingFights.Hit(c, c.HeroMember, 12, "Blast", maxHealth * 0.5 * c.Outcomes.RollIncomingSpread(0.6, c));
            });
            if (i % 4 == 0) ctx.ScheduleAt(SimTime.FromSeconds(at + 0.25), c => heal.HealAmount(c, c.HeroMember, maxHealth * 0.2 * c.Outcomes.RollIncomingSpread(0.6, c)));
        }
    };
}
