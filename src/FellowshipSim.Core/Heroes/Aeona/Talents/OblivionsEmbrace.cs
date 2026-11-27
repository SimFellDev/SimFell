namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 611: "Any overhealing done by Oblivion on a player applies a shield to them absorbing 25% of the overhealing amount,
/// stacking up to 15% of their maximum health. Oblivion's Embrace lasts for 8 seconds. Damage absorbed by Oblivion's Embrace is
/// reduced by 50%. Oblivion critical strikes deal 20% more damage." Oblivion's crit power times
/// <c>Constants.CritPowerBonusAdditiveMultiplier</c>; each Oblivion heal's overhealing adds
/// <c>Constants.OverhealToAbsorbMultiplier</c> of it to the member's absorb of effect 2736, up to <see cref="MaxAbsorb"/>,
/// for <see cref="TalentDuration"/> s, at consumption
/// scaler <c>Constants.AbsorbConsumptionScaler</c>, halved in a hit whose crit roll of the absorb succeeds
/// (<see cref="DamageTakenFormula.AbsorbDeductionCritScaler"/>): of the 499 applications one hit uses up in PFtrX9RZJxmv1QfT
/// fight 2, Hzc78X3TFPvMVnhb fight 3 and WcTBrQNX46m9axqP fight 12, the pool falls by 0.5 of the part in 145 and by 0.25 in
/// 354. Combat logs (PFtrX9RZJxmv1QfT fight 2): 1,519 applications of 1002736 at
/// 1,685 Oblivion heals. Game data (<c>GA_Lisa_Passive_Talent_InstantDamageSpender_Absorb</c>, game-data-authority): the graph
/// reads the absorb left (ubergraph 684), removes it (860) and applies min(left + 0.25 × overheal, cap) (1438, 1802).
/// </summary>
public partial class OblivionsEmbrace : Talent
{
    public const int AbsorbEffectId = 2736;

    /// <summary>
    /// The cap: <c>MaxHealthBasedAbsorbLimit</c> 0.15 × the healed member's MaxHealth × (1 + Aeona's Expertise). Game data:
    /// <c>GA_Lisa_Passive_Talent_InstantDamageSpender_Absorb</c> ubergraph 1484 (the heal target's MaxHealth), 1710 (× 0.15),
    /// 1083 and 1242 (the owner's Expertise + 1), 1756 (the product). Combat logs (3ZFzwxmn4JaYqR12 fight 1): the shield on
    /// the Aeona of max health 29,977 reaches 6,483 to 6,547 (0.15 × 29,977 = 4,497). The new part has no Expertise term:
    /// the first shield is 1,750 of an overheal of 7,002.
    /// </summary>
    public static double MaxAbsorb(Hero aeona, PartyMember member, SimTime now) =>
        Constants.MaxHealthBasedAbsorbLimit * member.Health.Max * (1.0 + aeona.Expertise(now));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var oblivion = aeona.Oblivion;
        oblivion.CritPowerMultiplier *= Constants.CritPowerBonusAdditiveMultiplier;
        aeona.OnHealingDone += (done, ability, member, ctx) =>
        {
            if (ability != oblivion || done.Overheal <= 0) return;
            var now = ctx.CurrentTime;
            double left = 0;
            foreach (var absorb in member.Absorbs)
            {
                if (absorb.EffectId == AbsorbEffectId && ReferenceEquals(absorb.Caster, aeona) && absorb.IsActive(now)) left += absorb.Amount;
            }
            double amount = Math.Min(left + done.Overheal * Constants.OverhealToAbsorbMultiplier, MaxAbsorb(aeona, member, now));
            ctx.ApplyAbsorb(member, aeona, AbsorbEffectId, amount, TalentDuration, Constants.AbsorbConsumptionScaler, oblivion);
        };
    }
}
