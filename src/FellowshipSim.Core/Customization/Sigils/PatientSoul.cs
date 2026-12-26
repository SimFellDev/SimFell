namespace FellowshipSim.Core.Customization.Sigils;

public partial class PatientSoul : Sigil
{
    public const int BuffEffectId = 2149;

    public const int PersistingBuffEffectId = 2150;

    public const double MaxHealthMultiplier = 1.05;

    public static readonly AuraDef Buff = AuraDef.Effect("Patient Soul", BuffEffectId);

    public static readonly AuraDef PersistingBuff = AuraDef.Effect("Patient Soul", PersistingBuffEffectId);

    public override int Id => SigilId;
    public override string Name => SigilName;

    public override void Bind(Hero hero)
    {
        var modifiers = new[]
        {
            StatModifier.Add(StatType.ExpertiseRating, ForRank(Tuned.BuffAdditionalExpertiseRatingByRank)),
            StatModifier.More(StatType.MaxHealth, Tuned.MaxHealthMultiplier),
        };
        hero.SituationalAuras.Add(Buff.WithModifiers(modifiers));
        hero.LoggedSituationalAuras.Add(PersistingBuff.WithModifiers(modifiers));
    }
}
