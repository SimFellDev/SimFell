using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class LunarFury : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Elarion elarion) return;
        elarion.Salvo.ChanceMultipliers.Add(id => id == HeartseekerBarrage.AbilityId ? Constants.InstantMarkTargetTalentIncreasedInstantMarkTriggerChanceChanceMultiplier : 1.0);
        elarion.Salvo.AddDamageMultiplier(Constants.IncreasedDamageDamageScale);
        elarion.Salvo.Eruption.AddDamageMultiplier(Constants.IncreasedDamageDamageScale);
    }
}
