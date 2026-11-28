namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 179: "When your Dawnbreaker Orb heals a player, 50% of that healing is also applied as an absorb shield on that
/// player for 12 seconds. The shield from Meticulous Runesmith stacks up to a maximum absorb value equal to 900% of your
/// Intellect. Damage absorbed by the shield is reduced by 50%." Tuning <c>HealToAbsorbScaler</c> 0.5, <c>AbsorbDuration</c> 12,
/// <c>AbsorbValueIntellectLimit</c> 9 and <c>AbsorbConsumptionScaler</c> 0.5; the absorb is effect 2289 (1002289). The
/// record's <c>IncreasedCriticalStrikeChance</c> 0.25 is effect 2048's. No talent of the logs grants effect 2048
/// (game-data-authority); combat logs: the orb's heals crit as often as Radiant Blast's, 51.5% and 50.9%.
/// </summary>
public partial class MeticulousRunesmith : Talent
{
    public const int AbsorbEffectId = 2289;

    public override string Name => TalentName;
    public override int Id => TalentId;

    /// <summary>
    /// The most a shield added to one running reaches: <c>AbsorbValueIntellectLimit</c> 9 × Intellect × (1 + Expertise).
    /// Combat logs, the Vigour slices of patch 0.5.1.0 (<c>MeticulousRunesmithLogTests</c>): of 17,741 added shields, 14,455
    /// are at it within 1% and 17,586 are above 9 × Intellect. 1cAfr4DvZKzMqV76 fight 10: 4,353 at Intellect 357 and
    /// Expertise 0.356 (9 × 357 × 1.356 = 4,357). A first shield has no Expertise term: 4,725 of 4,729 are half the heal.
    /// </summary>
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
            // Combat logs (1cAfr4DvZKzMqV76 fight 10): a first shield is the heal's half whole (@ 28.161, 8,415 of a heal of
            // 16,831 above a cap of 4,353), and a shield added to one running stops at the cap (@ 31.933: 5,048 left and 3,747
            // added give 4,353). Of the 7,654 added shields whose half is above the cap, 6,424 are at the cap and 65 at the half
            // (MeticulousRunesmithLogTests, patch 0.5.1.0).
            double amount = old == null ? added : Math.Min(old.Amount + added, cap);
            ctx.ApplyAbsorb(member, hero, AbsorbEffectId, amount, Constants.AbsorbDuration, Constants.AbsorbConsumptionScaler, vigour.DawnbreakerOrb);
        };
    }
}
