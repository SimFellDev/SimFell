using System.Text.Json.Serialization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public readonly record struct RankFocus(RankMeasure Measure, RankMeasure? Survival = null)
{
    public const string BalanceUnit = "balance score";

    [JsonIgnore]
    public string Name => NameOf(Measure);

    [JsonIgnore]
    public RankMeasure PrecisionMeasure => Measure == RankMeasure.Balance ? SurvivalOfBalance : Measure;

    [JsonIgnore]
    public IReadOnlyList<RankMeasure> OtherMeasures =>
        Survival is { } survival ? [.. new[] { RankMeasure.Dps, survival }.Where(IsOther)] : [];

    private RankMeasure SurvivalOfBalance => Survival ?? throw new InvalidOperationException("The balance score needs a survival measure.");

    public static IReadOnlyList<RankFocus> AllOf(Role role, bool incomingDamage)
    {
        if (SurvivalOf(role, incomingDamage) is not { } survival) return [new(RankMeasure.Dps)];
        return [new(RankMeasure.Dps, survival), new(survival, survival), new(RankMeasure.Balance, survival)];
    }

    public static IReadOnlyList<RankFocus> AllOf(string hero, SimSettings settings)
    {
        var role = GameHeroData.ByName(hero)?.Role ?? Role.Dps;
        return AllOf(role, settings.IncomingDamageFor(role));
    }

    public static RankFocus DefaultOf(Role role, bool incomingDamage) => DefaultIn(AllOf(role, incomingDamage));

    public static RankFocus DefaultOf(string hero, SimSettings settings) => DefaultIn(AllOf(hero, settings));

    public static RankFocus OfSaved(RankMeasure measure, RankMeasure? survival) =>
        new(measure, survival ?? (measure is RankMeasure.Ehrps or RankMeasure.Hps ? measure : null));

    public static string NameOf(RankMeasure measure) => measure switch
    {
        RankMeasure.Dps => UnitOf(measure),
        RankMeasure.Ehrps => "Self-sustain",
        RankMeasure.Hps => "Healing",
        _ => nameof(RankMeasure.Balance),
    };

    public static string UnitOf(RankMeasure measure) => measure == RankMeasure.Balance ? BalanceUnit : measure.ToString().ToUpperInvariant();

    public static bool LowerIsBetter(RankMeasure measure) => measure == RankMeasure.Ehrps;

    private static RankMeasure? SurvivalOf(Role role, bool incomingDamage) => role switch
    {
        Role.Healer when incomingDamage => RankMeasure.Hps,
        Role.Tank when incomingDamage => RankMeasure.Ehrps,
        _ => null,
    };

    private static RankFocus DefaultIn(IReadOnlyList<RankFocus> focuses) => focuses.Count == 1 ? focuses[0] : focuses.Single(f => f.Measure == RankMeasure.Balance);

    private bool IsOther(RankMeasure measure) => measure != Measure;
}
