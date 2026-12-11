using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

public sealed record SimSettings(int Iterations, double DurationSeconds, int TargetCount = 1, int FirstSeed = 1, int? DegreeOfParallelism = null,
    double LengthVariance = 0, bool HealthFollowsTime = true, double StartingSpirit = 0, bool Boss = true, DungeonProfile? Dungeon = null,
    bool ReactionDelays = true, double ProcReactionSeconds = SimSettings.DefaultProcReactionSeconds, double TargetError = 0, bool Deaths = true,
    IReadOnlyList<PartyMemberLine>? Party = null, bool IncomingDamage = true,
    int EnemyDifficulty = FightOptions.DefaultEnemyDifficulty, double ExternalHealingInterval = ExternalHealing.DefaultInterval,
    DamagePattern? Pattern = null)
{
    public const double DefaultProcReactionSeconds = 0.3;

    [System.Text.Json.Serialization.JsonIgnore]
    public FightOptions Fight => new(LengthVariance, HealthFollowsTime, StartingSpirit, Boss, Dungeon, ReactionDelays, ProcReactionSeconds)
    {
        Deaths = Deaths,
        IncomingDamage = IncomingDamage,
        EnemyDifficulty = EnemyDifficulty,
        ExternalHealingInterval = ExternalHealingInterval,
        Pattern = Pattern ?? DamagePattern.Default,
    };

    public bool IncomingDamageFor(Role heroRole) => IncomingDamage && heroRole != Role.Dps;

    public IReadOnlyList<PartyMemberLine> PartyFor(Role heroRole, string hero) =>
        Party ?? (IncomingDamage ? StandardParty.For(heroRole, hero) : []);

    public FightOptions FightFor(SimcProfile profile)
    {
        var role = GameHeroData.ByName(profile.Build.Hero)?.Role ?? Role.Dps;
        var played = this with { IncomingDamage = IncomingDamageFor(role) };
        var fight = played.Fight;
        var lines = played.PartyFor(role, profile.Build.Hero);
        if (lines.Count == 0) return fight;
        var hero = HeroImporter.Import(profile.Build);
        return fight with { Party = [.. lines.Select(l => l.Resolve(hero.Stats.TotalStamina, profile.Build.Armor))] };
    }
}
