namespace FellowshipSim.Core.Customization.Sigils;

/// <summary>
/// Sigil 46: "Standing still for a time grants you Patient Soul, increasing your Max Health and your Expertise
/// rating. Patient Soul persists for a time after you start moving." The game data has two effects of one ability (1487),
/// each with MaxHealth MultiplyCompound <see cref="MaxHealthMultiplier"/> and the rank's Expertise rating: 2149 while the
/// hero stands still (infinite) and 2150 for 6 s after it moves. The logs show the pair: D1fBhVPkwYKXWbpr fight 1, player 1,
/// has 2150 removed at 4.2 s, 2149 applied at 5.8 s and swapped for 2150 at 7.4 s, and its max health is 22,496 with either
/// and 21,425 with neither; zgxBpVKw2m71cDdk fight 5, the Xavian player, has 36,355 with it and 34,623 from 2150's removal
/// at 430.1 s; an Ardeos combatantinfo of RawGearStatsTests, whose logged health has it, shows 2150. The engine does not
/// simulate movement: a sim keeps 2149 up, a replay follows the log for both (situational auras).
/// </summary>
public partial class PatientSoul : Sigil
{
    public const int BuffEffectId = 2149;

    /// <summary>Game data: effect 2150, Patient Soul for 6 s after the hero moves.</summary>
    public const int PersistingBuffEffectId = 2150;

    /// <summary>Max health, every rank. Game data: effects 2149 and 2150, modifier MaxHealth MultiplyCompound 1.05.</summary>
    public const double MaxHealthMultiplier = 1.05;

    public static readonly AuraDef Buff = AuraDef.Effect("Patient Soul", BuffEffectId);

    public static readonly AuraDef PersistingBuff = AuraDef.Effect("Patient Soul", PersistingBuffEffectId);

    public override int Id => SigilId;
    public override string Name => SigilName;

    public override void Bind(Hero hero)
    {
        var modifiers = new[]
        {
            StatModifier.Add(StatType.ExpertiseRating, ForRank(Constants.BuffAdditionalExpertiseRatingByRank)),
            StatModifier.More(StatType.MaxHealth, MaxHealthMultiplier),
        };
        hero.SituationalAuras.Add(Buff.WithModifiers(modifiers));
        hero.LoggedSituationalAuras.Add(PersistingBuff.WithModifiers(modifiers));
    }
}
