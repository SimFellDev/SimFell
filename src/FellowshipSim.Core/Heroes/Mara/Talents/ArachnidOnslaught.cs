using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class ArachnidOnslaught : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var mara = (Mara)hero;
        mara.GetAbility<ArachnidAssault>()?.TargetMultipliers.Add((enemy, ctx) => mara.Hemorrhage.IsOn(enemy, ctx) ? Constants.IncreasedDamageWhenBleedDamageMultiplier : 1.0);
    }
}
