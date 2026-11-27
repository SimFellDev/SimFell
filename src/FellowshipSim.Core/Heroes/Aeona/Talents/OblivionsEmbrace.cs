namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 611: "Any overhealing done by Oblivion on a player applies a shield to them absorbing 25% of the overhealing amount,
/// stacking up to 15% of their maximum health. Oblivion's Embrace lasts for 8 seconds. Damage absorbed by Oblivion's Embrace is
/// reduced by 50%. Oblivion critical strikes deal 20% more damage." Oblivion's crit power times
/// <c>Constants.CritPowerBonusAdditiveMultiplier</c>; each Oblivion heal's overhealing adds
/// <c>Constants.OverhealToAbsorbMultiplier</c> of it to the member's absorb of effect 2736, up to
/// <c>Constants.MaxHealthBasedAbsorbLimit</c> of the member's max health, for <see cref="TalentDuration"/> s, at consumption
/// scaler <c>Constants.AbsorbConsumptionScaler</c>, halved in a hit whose crit roll of the absorb succeeds
/// (<see cref="DamageTakenFormula.AbsorbDeductionCritScaler"/>): of the 499 applications one hit uses up in PFtrX9RZJxmv1QfT
/// fight 2, Hzc78X3TFPvMVnhb fight 3 and WcTBrQNX46m9axqP fight 12, the pool falls by 0.5 of the part in 145 and by 0.25 in
/// 354. Combat logs (PFtrX9RZJxmv1QfT fight 2): 1,519 applications of 1002736 at
/// 1,685 Oblivion heals. UNVERIFIED: the new amount added to the absorb left (one absorb, game data AggregateByTarget, 1 stack,
/// refreshed) and the member's own max health as the cap's.
/// </summary>
public partial class OblivionsEmbrace : Talent
{
    public const int AbsorbEffectId = 2736;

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
            double amount = Math.Min(left + done.Overheal * Constants.OverhealToAbsorbMultiplier, Constants.MaxHealthBasedAbsorbLimit * member.Health.Max);
            ctx.ApplyAbsorb(member, aeona, AbsorbEffectId, amount, TalentDuration, Constants.AbsorbConsumptionScaler, oblivion);
        };
    }
}
