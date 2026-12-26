using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class ImpendingHeartseeker : Talent
{
    public const int BuffEffectId = 2317;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Impending Heartseeker", BuffEffectId,
        t.Of<Tuning>().ResetCooldownAndBuffBuffDuration) with { IsProc = true });

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<CelestialShot>() is not { } celestialShot) return;
        celestialShot.ImpetusConsumed += (ctx, _) => Grant(hero, ctx);
    }

    public static void Grant(Hero hero, SimulationContext ctx)
    {
        if (hero.GetAbility<HeartseekerBarrage>() is not { } barrage) return;
        hero.CooldownOf(barrage).ResetAll();
        hero.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
