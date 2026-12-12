namespace FellowshipSim.Core.Customization.Sigils;

public partial class InspiredAllegiance : Sigil
{
    public const int BuffEffectId = 2112;
    public const double BuffSeconds = 8.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("inspired_allegiance");

    public static readonly AuraDef Buff = AuraDef.Effect(SigilName, BuffEffectId, BuffSeconds) with { KeepsOnDeath = true, IsProc = true };

    public override int Id => SigilId;
    public override string Name => SigilName;

    public override void Bind(Hero hero)
    {
        var buff = Buff.WithModifiers(StatModifier.Add(StatType.HasteRating, ForRank(Constants.BuffAdditionalHasteRatingByRank)));
        var cooldownSeconds = ForRank(Constants.WeaponAbilityCooldownReductionInSecondsByRank);
        var rppm = new RealPpm(ProcKey, SigilProcsPerMinute);
        hero.OnCastCompleted += (_, _, now) =>
        {
            if (hero.SimContext is not { } ctx || !rppm.Roll(hero, ctx)) return;
            hero.Auras.Apply(buff, now);
            if (hero.WeaponAbility is { } weapon) hero.ReduceCooldown(weapon, SimTime.FromSeconds(cooldownSeconds), now);
        };
    }
}
