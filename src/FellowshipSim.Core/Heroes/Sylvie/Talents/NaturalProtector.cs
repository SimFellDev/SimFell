namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 173: "Your Ironleaf Ward and Safe Haven abilities shield players for 15 seconds, absorbing up to 1755% intellect
/// damage. Damage dealt to the shield is reduced by 50%." Effect 2240 (<c>TargetAbsorb.Duration</c> 18 s,
/// <c>AbsorbConsumptionScaler</c> 0.5): 17.55 × Intellect × (1 + Expertise) (WP05's absorb amount), on the warded ally and on
/// <see cref="MembersPerHaven"/> members of a Safe Haven.
/// </summary>
public partial class NaturalProtector : Talent
{
    public const int AbsorbEffectId = 2240;

    /// <summary>
    /// The mean count of members a Safe Haven shields: (1,033 applications of 1002240 − 333 for Ironleaf Ward casts) over 233
    /// Safe Haven casts in the 21 Sylvie slices, 3.0 (xkGbdm8aNDwTcgjF fight 17: 89 applications, 21 Ironleaf Wards and 18
    /// Safe Havens; p8VJDcBdxa7ghqG3 fight 124).
    /// </summary>
    public const double MembersPerHaven = 3.0;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        void Shield(SimulationContext ctx, PartyMember member, Ability ability)
        {
            var now = ctx.CurrentTime;
            double amount = Constants.TargetAbsorbIntellectCoefficient * hero.PrimaryAttribute(now) * (1.0 + hero.Expertise(now));
            ctx.ApplyAbsorb(member, hero, AbsorbEffectId, amount, Constants.TargetAbsorbDuration, Constants.TargetAbsorbAbsorbDamageMitigation, ability);
        }
        sylvie.IronleafWard.Warded += (ctx, member) => Shield(ctx, member, sylvie.IronleafWard);
        sylvie.SafeHaven.Placed += ctx =>
        {
            var members = sylvie.SafeHaven.AreaMembers(ctx, MembersPerHaven, LogIds.Effect(AbsorbEffectId));
            for (int i = 0; i < members.Count; i++) Shield(ctx, members[i], sylvie.SafeHaven);
        };
    }
}
