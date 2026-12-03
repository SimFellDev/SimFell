namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class MeticulousRunesmith : Talent
{
    public const int AbsorbEffectId = 2289;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public static double MaxAbsorb(Hero hero, SimTime now) =>
        Constants.AbsorbValueIntellectLimit * hero.PrimaryAttribute(now) * (1.0 + hero.Expertise(now));

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        vigour.DawnbreakerOrb.Healed += (ctx, done, member) =>
        {
            var now = ctx.CurrentTime;
            double added = (done.Amount + done.Overheal) * Constants.HealToAbsorbScaler;
            double cap = MaxAbsorb(hero, now);
            var old = member.Absorbs.FirstOrDefault(a => ReferenceEquals(a.Caster, hero) && a.EffectId == AbsorbEffectId && a.IsActive(now));
            double amount = old == null ? added : Math.Min(old.Amount + added, cap);
            ctx.ApplyAbsorb(member, hero, AbsorbEffectId, amount, Constants.AbsorbDuration, Constants.AbsorbConsumptionScaler, vigour.DawnbreakerOrb);
        };
    }
}
