namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheVehement : Glyph
{
    public const int DamageEffectId = 3193;
    public const string DamageName = "The Vehement's Disdain";
    private static readonly TallyName DamageTallyName = TallyName.Of(DamageName);
    public const int CounterEffectId = 3194;

    public const double MarkSeconds = 3.0;

    private readonly record struct CastMark(SimulationContext? Fight, SimTime Time);

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var threshold = (int)ForRank(Constants.CounterThresholdByRank);
        const double critCap = Constants.CritChanceThreshold;
        var counter = hero.Register(AuraDef.Effect(GlyphName, CounterEffectId, maxStacks: threshold - 1));
        var damageId = LogIds.Effect(DamageEffectId);
        var basicIds = hero.Abilities.Where(a => a.Category == AbilityCategory.Basic).Select(a => a.DamageLogId).ToHashSet();
        var marks = new Dictionary<int, Queue<CastMark>>();
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability.Category != AbilityCategory.Basic) return;
            var id = cast.Ability.DamageLogId;
            if (!marks.TryGetValue(id, out var queue)) marks[id] = queue = new();
            queue.Enqueue(new(cast.SimContext, cast.Time));
        };
        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.SimContext == null || dmg.Target == null || !basicIds.Contains(dmg.AbilityId)) return;
            if (!marks.TryGetValue(dmg.AbilityId, out var queue) || !TakeMark(queue, dmg.SimContext, dmg.Timestamp)) return;
            var hits = hero.Auras.GetStacks(counter, dmg.Timestamp) + 1;
            if (hits < threshold)
            {
                hero.Auras.Apply(counter, dmg.Timestamp, setStacks: hits);
                return;
            }
            hero.Auras.Remove(counter, dmg.Timestamp);
            var ctx = dmg.SimContext;
            var enemies = ctx.Outcomes.SelectTargets(damageId, ctx.ActiveEnemies, ctx);
            if (enemies.Count == 0) return;
            var falloff = enemies.Count > Constants.TargetCountScaling ? Math.Sqrt((double)Constants.TargetCountScaling / enemies.Count) : 1.0;
            var damage = dmg.Amount * (1.0 + Math.Min(hero.CritChance(dmg.Timestamp), critCap)) * falloff;
            foreach (var enemy in enemies)
            {
                ctx.ApplyDamage(hero, enemy, damage, damageId, DamageTallyName, canCrit: false, 0.0, 1.0);
            }
        };
    }

    private static bool TakeMark(Queue<CastMark> queue, SimulationContext fight, SimTime now)
    {
        while (queue.TryDequeue(out var mark))
        {
            if (mark.Fight != fight || mark.Time > now || (now - mark.Time).TotalSeconds > MarkSeconds) continue;
            return true;
        }
        return false;
    }
}
