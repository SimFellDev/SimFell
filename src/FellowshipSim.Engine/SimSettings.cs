using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

public sealed record SimSettings(int Iterations, double DurationSeconds, int TargetCount = 1, RunSeed? Seed = null, int? DegreeOfParallelism = null,
    double LengthVariance = 0, bool HealthFollowsTime = true, double StartingSpirit = 0, bool Boss = true, DungeonProfile? Dungeon = null,
    bool ReactionDelays = true, double ProcReactionSeconds = SimSettings.DefaultProcReactionSeconds, double TargetError = 0, bool Deaths = true,
    IReadOnlyList<PartyMemberLine>? Party = null, bool IncomingDamage = true,
    int EnemyDifficulty = FightOptions.DefaultEnemyDifficulty,
    DamagePattern? Pattern = null, PartyComposition? Composition = null, int MaxLegendaries = SimSettings.DefaultMaxLegendaries,
    int? DropTempers = null, FightSeeds? Seeds = null)
{
    public const double DefaultProcReactionSeconds = 0.3;

    public const int DefaultMaxLegendaries = 1;

    public SimSettings Seeded() => Seeds != null ? this : this with { Seeds = Seed is { } seed ? FightSeeds.Of(seed) : FightSeeds.New() };

    public SimSettings SeededFor(RunPart part, int round = 0, int build = 0)
    {
        var seeded = Seeded();
        return seeded with { Seeds = seeded.Seeds!.Value with { Part = part, Round = round, Build = build } };
    }

    public PartyComposition OthersFor(Role heroRole) =>
        Party is { } lines ? PartyComposition.Of(lines.Select(l => l.MemberRole)) : Composition ?? StandardParty.OthersOf(heroRole);

    public PartyComposition CompositionFor(Role heroRole) => OthersFor(heroRole).With(heroRole);

    [System.Text.Json.Serialization.JsonIgnore]
    public FightOptions Fight => new(LengthVariance, HealthFollowsTime, StartingSpirit, Boss, Dungeon, ReactionDelays, ProcReactionSeconds)
    {
        Deaths = Deaths,
        IncomingDamage = IncomingDamage,
        EnemyDifficulty = EnemyDifficulty,
        Pattern = Pattern ?? DamagePattern.Default,
    };

    public bool IncomingDamageFor(Role heroRole) => IncomingDamage && heroRole != Role.Dps;

    public IReadOnlyList<PartyMemberLine> PartyFor(Role heroRole, string hero) =>
        Party ?? (IncomingDamage ? StandardParty.For(OthersFor(heroRole), hero) : []);

    public FightOptions FightFor(SimcProfile profile)
    {
        var role = GameHeroData.ByName(profile.Build.Hero)?.Role ?? Role.Dps;
        var played = this with { IncomingDamage = IncomingDamageFor(role) };
        var fight = played.Fight with { Composition = CompositionFor(role) };
        var lines = played.PartyFor(role, profile.Build.Hero);
        if (lines.Count == 0) return fight;
        var hero = HeroImporter.Import(profile.Build);
        return fight with { Party = [.. lines.Select(l => l.Resolve(hero.Stats.TotalStamina, profile.Build.SheetArmor()))] };
    }
}
