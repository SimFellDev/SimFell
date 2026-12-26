using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class PunishingStrikes : Talent
{
    public const int BuffEffectId = 3095;
    public static readonly ProcKey ProcKey = ProcKey.Of("punishing_strikes");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId, maxStacks: t.Of<Tuning>().MaxStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Helena helena) return;
        hero.AddDefensiveProc(ProcKey, (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime, setStacks: Tuned.StacksAtProc));
        hero.OnDamageTaken += (taken, hit, ctx) =>
        {
            if (hero.FollowsLog || taken.Outcome != IncomingHitOutcome.Block || !ctx.Outcomes.RollProc(ProcKey, Tuned.ProcChance, ctx, hit.Enemy)) return;
            hero.Auras.Apply(Buff, ctx.CurrentTime, setStacks: Tuned.StacksAtProc);
        };
        var empowered = false;
        hero.OnCastResolving += cast =>
        {
            empowered = cast.Ability is MeasuredStrike && hero.Auras.HasAura(Buff, cast.Time);
            if (!empowered) return;
            hero.Auras.ConsumeStack(Buff, cast.Time);
            cast.DamageMultiplier *= Tuned.DamageMultiplier;
        };
        helena.VeteranOfWarMultipliers.Add((_, source) => source is MeasuredStrike && empowered ? Tuned.CooldownReducementMultiplier : 1.0);
    }
}
