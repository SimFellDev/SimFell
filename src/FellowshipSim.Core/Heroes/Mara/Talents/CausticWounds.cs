using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class CausticWounds : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("caustic_wounds");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var mara = (Mara)hero;
        var backstab = mara.GetAbility<Backstab>();
        if (backstab == null) return;
        backstab.Struck += (ctx, target) =>
        {
            if (mara.Hemorrhage.IsOn(target, ctx) && ctx.Outcomes.RollProc(ProcKey, Constants.ProcChance, ctx, target)) mara.CausticPoison.Strike(ctx, target);
        };
    }
}
