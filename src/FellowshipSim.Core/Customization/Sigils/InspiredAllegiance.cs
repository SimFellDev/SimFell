namespace FellowshipSim.Core.Customization.Sigils;

public partial class InspiredAllegiance : Sigil
{
    public const int BuffEffectId = 2112;
    public const double BuffSeconds = 8.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("inspired_allegiance");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(SigilName, BuffEffectId, t.Of<Tuning>().BuffSeconds)
        with { KeepsOnDeath = true, IsProc = true });

    public override int Id => SigilId;
    public override string Name => SigilName;

    public override void Bind(Hero hero)
    {
        var buff = hero.Register(hero.Tunings.Aura(Buff).WithModifiers(
            StatModifier.Add(StatType.HasteRating, ForRank(Tuned.BuffAdditionalHasteRatingByRank))));
        var cooldownSeconds = ForRank(Tuned.WeaponAbilityCooldownReductionInSecondsByRank);
        var rppm = new RealPpm(ProcKey, Tuned.SigilProcsPerMinute);
        hero.OnCastCompleted += (_, _, now) =>
        {
            if (hero.SimContext is not { } ctx || !rppm.Roll(hero, ctx)) return;
            hero.Auras.Apply(buff, now);
            if (hero.WeaponAbility is { } weapon) hero.ReduceCooldown(weapon, SimTime.FromSeconds(cooldownSeconds), now);
        };
    }
}
