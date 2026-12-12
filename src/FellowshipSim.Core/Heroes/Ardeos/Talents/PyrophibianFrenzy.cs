using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class PyrophibianFrenzy : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("pyrophibian_frenzy");
    public const double FirstAttackSeconds = 1.25;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var ardeos = (Ardeos)hero;
        var frogs = ardeos.GetAbility<FireFrogs>();
        if (frogs == null) return;
        ardeos.ForEveryDot(dot =>
        {
            dot.Hit += (in DamageContext hit) =>
            {
                if (hit.SimContext is not { } ctx || hit.Amount <= 0) return;
                if (ctx.Outcomes.RollProc(ProcKey, hit.IsCrit ? Constants.ProcChanceOnCrit : Constants.ProcChanceNotCrit, ctx)) frogs.Spawn(ctx, 1, FirstAttackSeconds);
            };
        });
    }
}
