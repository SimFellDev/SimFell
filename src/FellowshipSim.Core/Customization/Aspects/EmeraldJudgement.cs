using System.Globalization;
using System.Text.RegularExpressions;
using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Core.Customization.Aspects;

public partial class EmeraldJudgement : Aspect
{
    public const int DamageEffectId = 93;
    public const string DamageName = "Emerald Judgement";
    private static readonly TallyName DamageTallyName = TallyName.Of(DamageName);
    public const double Coefficient = 8.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("emerald_judgement");
    public override int Id => AspectId;
    public override string Name => AspectName;

    public override void Bind(Hero hero)
    {
        var rppm = new RealPpm(ProcKey, ForRank(Constants.PPMByRank));
        var logId = LogIds.Effect(DamageEffectId);
        const double coefficient = Coefficient;

        void Erupt(SimulationContext ctx, EnemyTarget target)
        {
            var firstStrike = hero.Gems.OfType<Emerald>().FirstOrDefault()?.FirstStrike;
            ctx.ApplyDamage(hero, target, logId, DamageTallyName, canCrit: true, c => new SimulationContext.HitNumbers(
                coefficient * hero.PrimaryAttribute(c.CurrentTime) * (1.0 + hero.Expertise(c.CurrentTime))
                    * hero.DamageScale(c.CurrentTime) * hero.DamageMultiplierAgainst(target, c.CurrentTime),
                hero.CritChanceAgainst(target, c.CurrentTime),
                hero.CritMultiplier(c.CurrentTime)),
                onLanded: firstStrike == null ? null : (c, dealt) => { if (dealt > 0.0) hero.Auras.Apply(firstStrike, c.CurrentTime); });
        }

        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.Target == null || dmg.Target.IsSleeping || dmg.SimContext == null || dmg.AbilityId == logId) return;
            if (rppm.Roll(hero, dmg.SimContext, dmg.Target)) Erupt(dmg.SimContext, dmg.Target);
        };
    }
}
