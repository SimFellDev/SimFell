namespace FellowshipSim.Core.Customization.Sigils;

public partial class VengefulSoul : Sigil
{
    public const int BuffEffectId = 2163;
    public const double BuffSeconds = 8.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("vengeful_soul");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Vengeful Soul", BuffEffectId, t.Of<Tuning>().BuffSeconds)
        with { IsProc = true });

    public override int Id => SigilId;
    public override string Name => SigilName;

    public override void Bind(Hero hero)
    {
        var buff = hero.Register(hero.Tunings.Aura(Buff).WithModifiers(
            StatModifier.Increased(StatType.PrimaryAttributeMultiplier, ForRank(Tuned.BuffAdditionalPrimaryStatByRank))));
        var rppm = new RealPpm(ProcKey, Tuned.SigilProcsPerMinute);
        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.IsCrit && dmg.SimContext is { } ctx && rppm.Roll(hero, ctx)) hero.Auras.Apply(buff, ctx.CurrentTime);
        };
        hero.OnHealingDone += (done, _, _, ctx) =>
        {
            if (done.IsCrit && rppm.Roll(hero, ctx)) hero.Auras.Apply(buff, ctx.CurrentTime);
        };
    }
}
