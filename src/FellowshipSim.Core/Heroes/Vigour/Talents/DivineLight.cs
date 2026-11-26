namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 650: "Every 3 casts of Radiant Blast grants you Divine Light, causing your next Circle of Light to be Free and have
/// 100% increased healing." Tuning <c>StacksAtProc</c> 3 and <c>PowerMultiplier</c> 2. UNVERIFIED: no Vigour slice of the patch
/// has the talent.
/// </summary>
public partial class DivineLight : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        int blasts = 0;
        SimulationContext? fight = null;
        vigour.RadiantBlast.Blasted += ctx =>
        {
            if (fight != ctx)
            {
                fight = ctx;
                blasts = 0;
            }
            if (++blasts < Constants.StacksAtProc) return;
            blasts = 0;
            vigour.CircleOfLight.NextCastFree = true;
            vigour.CircleOfLight.NextCastHealMultiplier = Constants.PowerMultiplier;
        };
    }
}
