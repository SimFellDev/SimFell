using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class Sledgehammer : Talent
{
    private static readonly TallyName TalentTallyName = TallyName.Of(TalentName);

    public const int DamageId = 2061;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<SkullCrusher>() is not { } skullCrusher) return;
        skullCrusher.Landed += (ctx, target, dealt) =>
        {
            if (dealt <= 0.0) return;
            var nearby = ctx.Outcomes.SelectTargets(DamageId, ctx.ActiveEnemiesExcept(target), ctx);
            if (nearby.Count == 0) return;
            var falloff = nearby.Count > Constants.TargetThresholdForDamageScale ? Math.Sqrt((double)Constants.TargetThresholdForDamageScale / nearby.Count) : 1.0;
            for (var i = 0; i < nearby.Count; i++)
            {
                ctx.ApplyDamage(hero, nearby[i], dealt * Constants.DamageScaler * falloff, DamageId, TalentTallyName, canCrit: false, 0.0, 1.0);
            }
        };
    }
}
