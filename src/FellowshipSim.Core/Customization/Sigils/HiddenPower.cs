namespace FellowshipSim.Core.Customization.Sigils;

public partial class HiddenPower : Sigil
{
    public const int StackEffectId = 2164;
    public const int BuffEffectId = 2165;
    public const double StackSeconds = 60.0;
    public const int StacksNeeded = 5;
    public const double BuffSeconds = 15.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("hidden_power");

    public static readonly AuraDef Stack = AuraDef.Tuned(t => AuraDef.Effect("Hidden Power", StackEffectId,
        t.Of<Tuning>().StackSeconds, t.Of<Tuning>().StacksNeeded) with { KeepsOnDeath = true, IsProc = true });

    public static readonly AuraDef Revealed = AuraDef.Tuned(t => AuraDef.Effect("Power Revealed", BuffEffectId,
        t.Of<Tuning>().BuffSeconds) with { KeepsOnDeath = true, IsProc = true });

    public override int Id => SigilId;
    public override string Name => SigilName;

    public override void Bind(Hero hero)
    {
        var revealed = hero.Register(hero.Tunings.Aura(Revealed).WithModifiers(
            StatModifier.Increased(StatType.PrimaryAttributeMultiplier, ForRank(Tuned.BuffAdditionalMainStatByRank))));
        var rppm = new RealPpm(ProcKey, Tuned.SigilProcsPerMinute);
        hero.OnCastCompleted += (_, _, now) =>
        {
            if (hero.SimContext is not { } ctx || hero.Auras.HasAura(revealed, now) || !rppm.Roll(hero, ctx)) return;
            if (hero.Auras.Apply(Stack, now).Stacks < Tuned.StacksNeeded) return;
            hero.Auras.Remove(Stack, now);
            hero.Auras.Apply(revealed, now);
        };
    }
}
