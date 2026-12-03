using FellowshipSim.Core.Heroes.Sylvie;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class UnyieldingBloom : Legendary
{
    public const int AbsorbEffectId = 2172;

    public static double ExpertiseFactor(Hero hero, SimTime now) => 1.0 + hero.Expertise(now);

    public override void Bind(Hero hero)
    {
        if (hero is not Sylvie sylvie) return;
        sylvie.HeartBloom.PulseHealed += (ctx, member, done) =>
        {
            if (done.Overheal <= 0) return;
            var now = ctx.CurrentTime;
            double left = 0;
            foreach (var absorb in member.Absorbs)
                if (absorb.EffectId == AbsorbEffectId && ReferenceEquals(absorb.Caster, hero) && absorb.IsActive(now)) left += absorb.Amount;
            double cap = Constants.MaxAbsorbMainStatFraction * hero.PrimaryAttribute(now) * (1.0 + hero.Expertise(now));
            double amount = Math.Clamp(left + done.Overheal * Constants.OverhealScaler, 0.0, cap) * ExpertiseFactor(hero, now);
            ctx.ApplyAbsorb(member, hero, AbsorbEffectId, amount, Constants.AbsorbBuffDuration, Constants.DamageScaler, sylvie.HeartBloom);
        };
    }
}
