using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class ResurgentWinds : Talent
{
    public const int BuffEffectId = 2074;
    public const int MaxStacks = 2;
    public static readonly ProcKey ProcKey = ProcKey.Of("resurgent_winds");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Resurgent Winds", BuffEffectId,
        t.Of<Tuning>().InstantNoCooldownProcDuration, t.Of<Tuning>().MaxStacks) with { IsProc = true });

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var highwind = hero.GetAbility<HighwindArrow>();
        if (highwind == null) return;
        highwind.HasResurgentWinds = true;

        void Grant(SimulationContext ctx)
        {
            hero.Auras.Apply(Buff, ctx.CurrentTime);
            hero.CooldownOf(highwind).GrantCharge(ctx.CurrentTime);
        }

        hero.GetAbility<LunarlightMark>()!.Cast += Grant;
        hero.OnCastCompleted += (ability, _, _) =>
        {
            if (hero.SimContext is not { } ctx || !IsOffensive(ability)) return;
            if (ctx.Outcomes.RollProc(ProcKey, Tuned.ProcChance, ctx)) Grant(ctx);
        };
    }

    private static bool IsOffensive(Ability ability) =>
        ability is FocusedShot or CelestialShot or Multishot or HighwindArrow or HeartseekerBarrage or StarfallVolley;
}
