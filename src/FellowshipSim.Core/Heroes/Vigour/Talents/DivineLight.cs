namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 650: "Every 3 casts of Radiant Blast grants you Divine Light, causing your next Circle of Light to be Free and have
/// 100% increased healing." Tuning <c>StacksAtProc</c> 3 and <c>PowerMultiplier</c> 2. UNVERIFIED: no Vigour slice of the patch
/// has the talent.
/// </summary>
public partial class DivineLight : Talent
{
    /// <summary>Effect 3103 "Divine Light": up to 4 stacks, each a free Circle of Light of twice the healing; no duration.</summary>
    public const int BuffEffectId = 3103;
    public const int BuffMaxStacks = 4;
    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, maxStacks: BuffMaxStacks);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        vigour.CircleOfLight.Empowerment = Buff;
        vigour.CircleOfLight.EmpoweredHealMultiplier = Constants.PowerMultiplier;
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
            vigour.Auras.Apply(Buff, ctx.CurrentTime);
        };
    }
}
