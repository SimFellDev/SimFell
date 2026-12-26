using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class KillEmAll : Talent
{
    public const int EffectId = 3160;
    public const double CooldownAcceleration = 1.6;
    public static readonly ProcKey ProcKey = ProcKey.Of("kill_em_all");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Kill Em All", EffectId,
        t.Of<Tuning>().AlwaysHitWindowBuffBuffDuration, t.Of<Tuning>().AlwaysHitWindowBuffBuffMaxStacks) with { IsProc = true });

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<HeavyStrike>() is not { } heavyStrike) return;
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is not (WildSwing or FaceBreaker or SkullCrusher or HammerStorm or CullingStrike or ChainLightning
                or LeapSmash or RagingTempest) || hero.SimContext is not { } ctx) return;
            if (!ctx.Outcomes.RollProc(ProcKey, Tuned.AlwaysHitWindowBuffProcChance, ctx)) return;
            hero.CooldownOf(heavyStrike).ResetAll();
            if (Tuned.AlwaysHitWindowBuffBuffMaxStacks > 0) hero.Auras.Apply(Buff, now, setStacks: Tuned.AlwaysHitWindowBuffBuffMaxStacks);
        };
        hero.CooldownAccelerations.Add((ability, now) => ability == heavyStrike && hero.Auras.HasAura(Buff, now) ? Tuned.CooldownAcceleration : 0.0);
        hero.CooldownAccelerationAuraIds.Add(Buff.Id);
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != heavyStrike || !hero.Auras.HasAura(Buff, cast.Time)) return;
            hero.Auras.ConsumeStack(Buff, cast.Time);
            cast.DamageMultiplier *= Tuned.AutoAttackBuffTalentAlwaysHitWindowBuffBuffAutoAttackBuffDamageScaler;
        };
    }
}
