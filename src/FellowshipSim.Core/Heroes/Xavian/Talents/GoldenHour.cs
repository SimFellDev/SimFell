using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class GoldenHour : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("golden_hour");
    public const int BuffEffectId = 2661;
    public const int OmegaStacks = 1;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        t.Of<Tuning>().BuffCritChanceIncreaseDuration));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var xavian = (Xavian)hero;
        var omnistrike = xavian.GetAbility<Omnistrike>()!;
        xavian.BrilliantFlash.AddDamageMultiplier(Tuned.InstantSingleTargetHealOrDamageTalentPowerScaler);
        omnistrike.Struck += ctx =>
        {
            if (!hero.Auras.HasAura(Buff, ctx.CurrentTime)) return;
            hero.Auras.Remove(Buff, ctx.CurrentTime);
            if (Tuned.OmegaStacks > 0) hero.Auras.Apply(OmegaReprieval.Buff, ctx.CurrentTime, Tuned.OmegaStacks);
        };
        xavian.OffensiveAbilityUsed += (ctx, _) =>
        {
            if (!ctx.Outcomes.RollProc(ProcKey, Tuned.ProcChance, ctx)) return;
            hero.CooldownOf(omnistrike).ResetAll();
            hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
    }
}
