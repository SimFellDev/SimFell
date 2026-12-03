namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class AscendingAvatar : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        vigour.Levitate.Levitated += ctx => vigour.AvatarOfLight.Enlighten(ctx, Constants.ChargedMovementSpeedSelfBuffDuration);
    }
}
