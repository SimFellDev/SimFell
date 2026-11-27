namespace FellowshipSim.Core.Heroes.Xavian.Talents;

/// <summary>
/// Talent 574: "Your Shining Halo heals one ally standing in its radius for 30% of the total damage it dealt each tick."
/// Effect 2656 (<c>BP_Sune_DroppedPulseAoe_AoeActor</c> offsets 2166, 5122 to 5348, 3107 to 3401): each pulse's damage ×
/// <see cref="Constants.HealsAllyDamageToHealingScaler"/> as <c>SetByCaller.HealingValue</c>, preset <c>Empty</c> (no Expertise,
/// HealScale, crit or healing taken multiplier), on one member by <c>CRAbilityTargetSelectionPolicy_RemainingHealthActorSet</c>.
/// A sim has no positions: the member is the living member of the least health share. UNVERIFIED: whether the policy ranks
/// by share or by amount.
/// </summary>
public partial class HealingHalo : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var halo = ((Xavian)hero).ShiningHalo;
        halo.Pulsed += (ctx, dealt) =>
        {
            if (dealt <= 0) return;
            PartyMember? least = null;
            foreach (var member in ctx.Party)
            {
                if (member.Health.IsDead) continue;
                if (least == null || member.Health.Share < least.Health.Share) least = member;
            }
            if (least != null) halo.HealAmount(ctx, least, dealt * Constants.HealsAllyDamageToHealingScaler);
        };
    }
}
