namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class DivineLight : Talent
{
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
