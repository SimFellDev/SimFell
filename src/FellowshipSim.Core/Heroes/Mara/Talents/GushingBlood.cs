using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class GushingBlood : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var mara = (Mara)hero;
        mara.Hemorrhage.ReapplicationTargets = (ctx, target) => hero.Auras.HasAura(MaidenOfDeath.Buff, ctx.CurrentTime)
            ? ctx.ActiveEnemiesExcept(target).OrderBy(e => mara.Hemorrhage.IsOn(e, ctx)).Take(Constants.AdditionalMaxTargets)
            : null;
        mara.Hemorrhage.TargetMultipliers.Add((enemy, ctx) => mara.SeethingPoison.IsOn(enemy, ctx) ? Constants.ChargedDoubleAttackBuilderPoisonBleedMultiplier : 1.0);
    }
}
