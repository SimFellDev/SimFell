namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 611: "Any overhealing done by Oblivion on a player applies a shield to them absorbing 25% of the overhealing amount,
/// stacking up to 15% of their maximum health. Oblivion's Embrace lasts for 8 seconds. Damage absorbed by Oblivion's Embrace is
/// reduced by 50%. Oblivion critical strikes deal 20% more damage." Oblivion's crit power times
/// <c>Constants.CritPowerBonusAdditiveMultiplier</c>; each Oblivion heal's overhealing adds
/// <c>Constants.OverhealToAbsorbMultiplier</c> of it to the member's absorb of effect 2736, up to
/// <c>Constants.MaxHealthBasedAbsorbLimit</c> of the member's max health, for <see cref="TalentDuration"/> s, at consumption
/// scaler <c>Constants.AbsorbConsumptionScaler</c>. Combat logs (PFtrX9RZJxmv1QfT fight 2): 1,519 applications of 1002736 at
/// 1,685 Oblivion heals. UNVERIFIED: the new amount added to the absorb left (one absorb, game data AggregateByTarget, 1 stack,
/// refreshed) and the member's own max health as the cap's.
/// </summary>
public partial class OblivionsEmbrace : Talent
{
    public const int AbsorbEffectId = 2736;

    /// <summary>
    /// The share of a hit's absorbed part the absorb loses. Combat logs (PFtrX9RZJxmv1QfT fight 2, player 5): an absorb of 240
    /// at 100.324 s takes 963 of a Stagger tick and ends, one of 440 at 101.226 s takes 1761 of a hit and ends: 0.25 each, half
    /// the record's <c>Constants.AbsorbConsumptionScaler</c> (0.5). UNVERIFIED: the second half's source, and a second fight.
    /// </summary>
    public const double LoggedConsumptionScaler = 0.25;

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
            ctx.ApplyAbsorb(member, aeona, AbsorbEffectId, amount, TalentDuration, LoggedConsumptionScaler, oblivion);
        };
    }
}
