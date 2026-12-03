using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class ZenithTechnique : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var halo = ((Xavian)hero).ShiningHalo;
        hero.GetAbility<SkyCrash>()!.Crashed += ctx => halo.Extend(ctx, Constants.TargetedLeapAoeReplacesPulseAoeDurationExtension);
    }
}
