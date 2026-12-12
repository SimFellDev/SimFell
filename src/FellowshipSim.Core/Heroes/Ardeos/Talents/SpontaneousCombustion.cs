using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class SpontaneousCombustion : Talent
{
    public static readonly ProcKey SearingBlazeProcKey = ProcKey.Of("spontaneous_combustion_searing_blaze");
    public static readonly ProcKey EngulfingFlamesProcKey = ProcKey.Of("spontaneous_combustion_engulfing_flames");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        Empower(hero.GetAbility<SearingBlaze>()?.Dot, SearingBlazeProcKey);
        Empower(hero.GetAbility<EngulfingFlames>()?.Dot, EngulfingFlamesProcKey);
    }

    private static void Empower(DamageOverTime? dot, ProcKey procKey) =>
        dot?.TickCritChanceBonuses.Add((ctx, instance) => ctx.Outcomes.RollProc(procKey, Constants.Chance, ctx, instance.Target) ? Constants.CritChanceAdded : 0.0);
}
