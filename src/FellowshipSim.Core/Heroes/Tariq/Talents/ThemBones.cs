using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class ThemBones : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("them_bones");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability is not SkullCrusher || hero.SimContext is not { } ctx) return;
            if (ctx.Outcomes.RollProc(ProcKey, Constants.ProcAddedCritChanceChance, ctx, cast.Target)) cast.CritChance += Constants.ProcAddedCritChanceAddedCritChance;
        };
    }
}
