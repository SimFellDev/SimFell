using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class RisingSun : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("rising_sun");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var xavian = (Xavian)hero;
        xavian.GetAbility<Omnistrike>()!.Struck += ctx =>
        {
            if (ctx.Outcomes.RollProc(ProcKey, Constants.AoeMeleeTalentResetCdAtTargetInstantAoeProcChance, ctx)) xavian.CooldownOf(xavian.SolarBlades).ResetAll();
        };
    }
}
