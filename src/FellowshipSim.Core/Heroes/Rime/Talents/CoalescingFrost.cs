using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class CoalescingFrost : Talent
{
    public const int DebuffEffectId = 2306;
    public const int DamageEffectId = 2300;
    public const double DurationSeconds = 3.0;
    public const double CritDoubleStackChance = 0.5;
    public const string DoubleStackProc = "coalescing_frost_double";

    public override string Name => TalentName;
    public override int Id => TalentId;

    private readonly Dictionary<EnemyTarget, (int Stacks, int Version)> _stacks = new();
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

        int added = crit && ctx.Outcomes.RollProc(DoubleStackProc, CritDoubleStackChance, ctx, target) ? 2 : 1;
        var (stacks, version) = _stacks.GetValueOrDefault(target);
        int expected = version + 1;
        _stacks[target] = (stacks + added, expected);
        ctx.Schedule(SimTime.FromSeconds(DurationSeconds), c =>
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
        int around = 0;
        for (int i = 0; i < struck.Count; i++)
        {
            if (struck[i] != target) around++;
        }
        double falloff = around > Constants.ChanneledBeamSingleDamageTalentDelayedAoeTargetCountThreshold ? Math.Sqrt((double)Constants.ChanneledBeamSingleDamageTalentDelayedAoeTargetCountThreshold / around) : 1.0;
        for (int i = 0; i < struck.Count; i++)
        {
            eruption.DealDamage(ctx, struck[i], damageMultiplier: state.Stacks * (struck[i] == target ? 1.0 : falloff));
        }
    }

    private sealed class Eruption : Ability
    {
        public Eruption(Rime owner) : base(owner, LogIds.Effect(DamageEffectId), TalentName)
        {
            BaseCoefficient = Constants.ChanneledBeamSingleDamageTalentDelayedAoeDamageDividerToInt;
            AoeTargetThreshold = Constants.ChanneledBeamSingleDamageTalentDelayedAoeTargetCountThreshold;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
