using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class CoalescingFrost : Talent
{
    public const int DebuffEffectId = 2306;
    public const int DamageEffectId = 2300;
    public const double DurationSeconds = 3.0;
    public const double CritDoubleStackChance = 0.5;
    public const int CritDoubleStackAmount = 2;
    public static readonly ProcKey DoubleStackProc = ProcKey.Of("coalescing_frost_double");

    public override string Name => TalentName;
    public override int Id => TalentId;

    private readonly record struct StackState(int Stacks, int Version);

    private readonly Dictionary<EnemyTarget, StackState> _stacks = new();
    private SimulationContext? _fight;
    private Eruption? _eruption;

    public override void Bind(Hero hero)
    {
        var rime = (Rime)hero;
        var torrent = rime.GetAbility<FreezingTorrent>();
        if (torrent == null) return;
        _eruption = new Eruption(rime);
        hero.OnDamageDealtBy(torrent.DamageLogId, (in dmg) =>
        {
            if (dmg.Amount > 0 && dmg.Target != null && dmg.SimContext != null)
            {
                AddStacks(dmg.SimContext, dmg.Target, dmg.IsCrit);
            }
        });
    }

    private void AddStacks(SimulationContext ctx, EnemyTarget target, bool crit)
    {
        if (_fight != ctx)
        {
            _stacks.Clear();
            ctx.EnemyDemising += (c, enemy) => Erupt(c, enemy, dying: true);
            _fight = ctx;
        }

        var added = crit && ctx.Outcomes.RollProc(DoubleStackProc, Tuned.CritDoubleStackChance, ctx, target) ? Tuned.CritDoubleStackAmount : 1;
        var (stacks, version) = _stacks.GetValueOrDefault(target);
        var expected = version + 1;
        _stacks[target] = new(stacks + added, expected);
        ctx.Schedule(SimTime.FromSeconds(Tuned.DurationSeconds), c =>
        {
            if (_stacks.TryGetValue(target, out var current) && current.Version == expected) Erupt(c, target, dying: false);
        }, "Coalescing Frost expires");
    }

    private void Erupt(SimulationContext ctx, EnemyTarget target, bool dying)
    {
        if (!_stacks.Remove(target, out var state) || state.Stacks <= 0) return;
        var enemies = dying ? ctx.ActiveEnemiesExcept(target) : ctx.ActiveEnemies;
        if (enemies.Count == 0) return;
        var eruption = _eruption!;
        var struck = ctx.Outcomes.SelectTargets(eruption.DamageLogId, enemies, ctx);
        var around = 0;
        for (var i = 0; i < struck.Count; i++)
        {
            if (struck[i] != target) around++;
        }
        var falloff = around > Tuned.ChanneledBeamSingleDamageTalentDelayedAoeTargetCountThreshold ? Math.Sqrt((double)Tuned.ChanneledBeamSingleDamageTalentDelayedAoeTargetCountThreshold / around) : 1.0;
        for (var i = 0; i < struck.Count; i++)
        {
            eruption.DealDamage(ctx, struck[i], damageMultiplier: state.Stacks * (struck[i] == target ? 1.0 : falloff));
        }
    }

    private sealed class Eruption : Ability
    {
        public Eruption(Rime owner) : base(owner, LogIds.Effect(DamageEffectId), TalentName)
        {
            var tuned = Tunings.Of<Tuning>();
            BaseCoefficient = tuned.ChanneledBeamSingleDamageTalentDelayedAoeDamageDividerToInt;
            AoeTargetThreshold = tuned.ChanneledBeamSingleDamageTalentDelayedAoeTargetCountThreshold;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
