using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Core.Dungeons.Affixes;

public sealed partial class AnomalousOrbs : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    public const string OrbName = AnomalousOrbGameCreature.NAME;

    private static readonly TallyName OrbTallyName = TallyName.Of(OrbName);

    public const double RuleOrbSeconds = 13.0;

    public const double PartyFirstStopSeconds = 2.15;

    public const double PartyRecastStopSeconds = 2.15;

    private static readonly AffixSpawn OrbSpawn = new(OrbName, AnomalousOrbGameCreature.BASE_HEALTH, RuleOrbSeconds, Priority: true,
        AnomalousOrbGameCreature.SPIRIT_POINTS);

    public static readonly AuraDef Instability = AuraDef.Effect("Anomalous Instability", AnomalousInstabilityEffectId,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, AnomalousInstabilityIncomingDamageMultiplier));

    public static readonly IReadOnlyDictionary<GemColor, AuraDef> Residue = new Dictionary<GemColor, AuraDef>
    {
        [GemColor.Topaz] = ResidueOf("Topaz", AnomalousResidueTopazEffectId),
        [GemColor.Sapphire] = ResidueOf("Sapphire", AnomalousResidueSapphireEffectId),
        [GemColor.Ruby] = ResidueOf("Ruby", AnomalousResidueRubyEffectId),
        [GemColor.Emerald] = ResidueOf("Emerald", AnomalousResidueEmeraldEffectId),
        [GemColor.Diamond] = ResidueOf("Diamond", AnomalousResidueDiamondEffectId),
        [GemColor.Amethyst] = ResidueOf("Amethyst", AnomalousResidueAmethystEffectId),
    };

    private static AuraDef ResidueOf(string colour, int effectId) =>
        AuraDef.Effect($"Anomalous Residue: {colour}", effectId, Constants.AnomalousResidueDuration, Constants.AnomalousResidueMaxStacks);

    private static readonly GemColor[] Colours = [GemColor.Amethyst, GemColor.Diamond, GemColor.Emerald, GemColor.Ruby, GemColor.Sapphire, GemColor.Topaz];

    public static void SetResidue(Hero hero, GemColor colour, int stacks, SimTime now)
    {
        if (hero.Gems.FirstOrDefault(g => g.Color == colour) is not { } gem)
        {
            if (stacks == 0) return;
            gem = Gem.Create(colour);
            hero.Gems.Add(gem);
            gem.Bind(hero);
        }
        gem.ChangePower(gem.BasePower + ResiduePower(hero, stacks), now);
    }

    internal static double MostResiduePower(Hero hero) => ResiduePower(hero, Constants.AnomalousResidueMaxStacks);

    private static double ResiduePower(Hero hero, int stacks) =>
        Constants.AnomalousResidueAdditionalGemPowerPerStack * stacks * hero.RelicPassives.Aggregate(1.0, (m, r) => m * r.GemPowerMultiplier);

    internal override void Begin(AffixRun run)
    {
        var ctx = run.Context;
        var hero = run.Hero;
        void Follow(Aura aura, SimTime now)
        {
            foreach (var (colour, def) in Residue)
            {
                if (aura.Def == def) SetResidue(hero, colour, hero.Auras.GetStacks(def, now), now);
            }
        }
        void Gained(Aura aura, int _, SimTime now) => Follow(aura, now);
        hero.Auras.OnGained += Gained;
        hero.Auras.OnRemoved += Follow;
        run.Ended += c =>
        {
            hero.Auras.OnGained -= Gained;
            hero.Auras.OnRemoved -= Follow;
            foreach (var (colour, def) in Residue)
            {
                hero.Auras.Remove(def, c.CurrentTime);
                SetResidue(hero, colour, 0, c.CurrentTime);
            }
        };

        var orbs = new Dictionary<EnemyTarget, Orb>(ReferenceEqualityComparer.Instance);
        run.EnemyEntered += (c, enemy) =>
        {
            if (enemy.TallyName != OrbTallyName || orbs.ContainsKey(enemy)) return;
            enemy.IsPriority = true;
            orbs[enemy] = new Orb(enemy, Colours[Math.Min(Colours.Length - 1, (int)c.Outcomes.RollDelay(Colours.Length, c))], c);
        };
        ctx.EnemyDemising += (c, enemy) =>
        {
            if (!orbs.Remove(enemy, out var orb)) return;
            orb.End(c);
            if (!orb.Detonated) hero.Auras.Apply(Residue[orb.Colour], c.CurrentTime);
        };

        if (run.Dungeon.Pulls.Any(p => p.Groups.Any(g => g.TallyName == OrbTallyName))) return;
        _ = new ModifierTimer(run, Constants.SpawnTimeMin, Constants.SpawnTimeMax, paused: true, c => SpawnWave(run, c));
    }

    private sealed class Orb
    {
        public readonly EnemyTarget Enemy;
        public readonly GemColor Colour;
        public bool Detonated;
        private ScheduledEvent? _next, _stop;
        private bool _cast;

        public Orb(EnemyTarget enemy, GemColor colour, SimulationContext ctx)
        {
            Enemy = enemy;
            Colour = colour;
            enemy.Interrupted += (c, _) => Stopped(c, DetonateInterruptCooldown);
            enemy.CastChanged += (c, e) =>
            {
                if (e.IsCasting) e.Auras.Remove(Instability, c.CurrentTime);
                else e.Auras.Apply(Instability, c.CurrentTime);
            };
            enemy.Auras.Apply(Instability, ctx.CurrentTime);
            _next = ctx.Schedule(SimTime.FromSeconds(DetonateInitialCooldown), Cast, "Detonate");
        }

        private void Cast(SimulationContext ctx)
        {
            _next = null;
            if (Enemy.IsSleeping) return;
            var stop = _cast ? PartyRecastStopSeconds : PartyFirstStopSeconds;
            _cast = true;
            Enemy.BeginCast(ctx, DetonateAbilityName, DetonateCastTime, c =>
            {
                _stop?.Cancel();
                Detonated = true;
                c.RemoveEnemy(Enemy, defeated: true, died: true);
            });
            _stop = ctx.Schedule(SimTime.FromSeconds(stop), c =>
            {
                _stop = null;
                if (Enemy.StopCastByParty(c)) Stopped(c, DetonateCcCooldown);
            }, "Detonate stopped");
        }

        private void Stopped(SimulationContext ctx, double recast)
        {
            _stop?.Cancel();
            _stop = null;
            _next?.Cancel();
            _next = ctx.Schedule(SimTime.FromSeconds(recast), Cast, "Detonate");
        }

        public void End(SimulationContext ctx)
        {
            _next?.Cancel();
            _stop?.Cancel();
            Enemy.StopCast();
            Enemy.Auras.Remove(Instability, ctx.CurrentTime);
        }
    }

    public const string DetonateAbilityName = "Detonate";

    private static void SpawnWave(AffixRun run, SimulationContext ctx)
    {
        if (!run.BossFight && !ctx.ActiveEnemies.Any(e => !e.IsBoss && e.TallyName != OrbTallyName)) return;
        for (var i = 0; i < Constants.NumOfOrbs; i++)
        {
            var delay = ctx.Outcomes.RollDelay(Constants.OrbRandomMaxDelayBetweenIndividualOrbSpawn, ctx);
            ctx.Schedule(SimTime.FromSeconds(delay),
                _ => run.Spawn(OrbSpawn),
                "Anomalous Orb");
        }
    }
}
