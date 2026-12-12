namespace FellowshipSim.Core.Customization.Sigils;

public partial class HiddenPower : Sigil
{
    public const int StackEffectId = 2164;
    public const int BuffEffectId = 2165;
    public const double StackSeconds = 60.0;
    public const int StacksNeeded = 5;
    public const double BuffSeconds = 15.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("hidden_power");

    public static readonly AuraDef Stack = AuraDef.Effect("Hidden Power", StackEffectId, StackSeconds, StacksNeeded) with { KeepsOnDeath = true, IsProc = true };

    public override int Id => SigilId;
    public override string Name => SigilName;

    public override void Bind(Hero hero)
    {
        var revealed = hero.Register(AuraDef.Effect("Power Revealed", BuffEffectId, BuffSeconds,
            modifiers: StatModifier.Increased(StatType.PrimaryAttributeMultiplier, ForRank(Constants.BuffAdditionalMainStatByRank))) with { KeepsOnDeath = true, IsProc = true });
        var rppm = new RealPpm(ProcKey, SigilProcsPerMinute);
        hero.OnCastCompleted += (_, _, now) =>
        {
            if (hero.SimContext is not { } ctx || hero.Auras.HasAura(revealed, now) || !rppm.Roll(hero, ctx)) return;
            if (hero.Auras.Apply(Stack, now).Stacks < StacksNeeded) return;
            hero.Auras.Remove(Stack, now);
            hero.Auras.Apply(revealed, now);
        };
    }
}
