using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

public static class TankFights
{
    public const string Actions = "actions=shield_slam";

    public static readonly DamagePattern NoHits = DamagePattern.None;

    public static CharacterBuild Build(double maxHealth) => new() { Hero = "Helena", Stamina = 500, PrimaryStat = 200, MaxHealth = maxHealth };

    public static FightOptions Options(double interval = ExternalHealing.DefaultInterval, bool deaths = true) =>
        new() { IncomingDamage = true, Pattern = NoHits, ExternalHealingInterval = interval, Deaths = deaths };

    public static MonteCarloSimulator Simulator(double maxHealth, Action<SimulationContext, IncomingFights.TestHeal, ScriptedIncomingHits?> schedule,
        bool scripted = true) =>
        new(() =>
        {
            var hero = HeroImporter.Import(Build(maxHealth));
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
