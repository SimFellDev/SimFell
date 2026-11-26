namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 181: "Your Levitate ability grants you Avatar of Light for 5 seconds." Tuning
/// <c>ChargedMovementSpeedSelfBuff.Duration</c> 5. UNVERIFIED: no Vigour slice of the patch has the talent.
/// </summary>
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
