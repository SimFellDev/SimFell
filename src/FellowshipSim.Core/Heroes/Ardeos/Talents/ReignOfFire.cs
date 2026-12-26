using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class ReignOfFire : Talent
{
    public const int EffectId = 2301;
    public const int MaxStacks = 2;
    public static readonly ProcKey ProcKey = ProcKey.Of("reign_of_fire");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Reign of Fire", EffectId,
        t.Of<Tuning>().PlacedProjectileAoeHasChargesCastedDotDetonateChargeRecoveryProcBuffDuration, t.Of<Tuning>().MaxStacks) with { IsProc = true });

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var fireBall = hero.GetAbility<FireBall>();
        if (fireBall == null) return;
        var rppm = new RealPpm(ProcKey, Tuned.PlacedProjectileAoeHasChargesCastedDotDetonateChargeRecoveryProcPPM);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is not Detonate || hero.SimContext is not { } ctx || !rppm.Roll(hero, ctx)) return;
            hero.CooldownOf(fireBall).GrantCharge(now);
            hero.Auras.Apply(Buff, now);
        };
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != fireBall || !hero.Auras.HasAura(Buff, cast.Time)) return;
            hero.Auras.ConsumeStack(Buff, cast.Time);
            cast.CritChance += Tuned.PlacedProjectileAoeHasChargesCastedDotDetonateChargeRecoveryProcCritChanceIncrease;
        };
    }
}
