using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class Oathshatter : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var heartSplitter = hero.GetAbility<HeartSplitter>();
        if (heartSplitter == null) return;
        heartSplitter.CritChanceBonus += Constants.IncreasedCritChanceAdditionalCritChance;
        var id = LogIds.Effect(HeartSplitter.ExsanguinateEffectId);
        heartSplitter.Exsanguinated += (ctx, target, damage, crit) =>
        {
            if (!crit) return;
            var others = ctx.Outcomes.SelectTargets(id, ctx.ActiveEnemiesExcept(target), ctx).Where(e => e != target).ToList();
            if (others.Count == 0) return;
            var falloff = others.Count > Constants.TargetThresholdScaling ? Math.Sqrt((double)Constants.TargetThresholdScaling / others.Count) : 1.0;
            foreach (var enemy in others)
            {
                ctx.ApplyDamage(hero, enemy, damage * Constants.AoeDamageScaler * falloff, id, HeartSplitter.ExsanguinateTallyName, canCrit: false, 0.0, 1.0,
                    abilityGroup: heartSplitter.TallyName);
            }
        };
    }
}
