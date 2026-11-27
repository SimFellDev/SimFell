using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

/// <summary>
/// A Monte Carlo sim's fights: <see cref="Iterations"/> fights of <see cref="Dungeon"/>'s pulls, or, when it is null,
/// of <see cref="DurationSeconds"/> against <see cref="TargetCount"/> training dummies. Fight i has seed
/// <see cref="FirstSeed"/> + i. <see cref="DegreeOfParallelism"/> is the most threads the fights use; null is
/// <see cref="MonteCarloSimulator.DefaultDegreeOfParallelism"/>. <see cref="LengthVariance"/>,
/// <see cref="HealthFollowsTime"/>, <see cref="StartingSpirit"/>, <see cref="Boss"/>, <see cref="Dungeon"/>,
/// <see cref="ReactionDelays"/> and <see cref="ProcReactionSeconds"/> are each fight's
/// <see cref="FightOptions"/>; targets lose their health over each fight, the hero takes a player's reaction time, and a
/// proc reaches the action lists <see cref="ProcReactionSeconds"/> after its gain unless told otherwise, as the Sim page has them.
/// A <see cref="TargetError"/> above 0 is SimulationCraft's <c>target_error</c>: the margin of error of the mean DPS at 95%
/// confidence, in percent of the mean, at which the sim ends; <see cref="Iterations"/> is then the most fights.
/// <see cref="Deaths"/> is the fight's <see cref="FightOptions.Deaths"/>: false stops a party member's health at 1.
/// <see cref="IncomingDamage"/> is the fight's <see cref="FightOptions.IncomingDamage"/>, for a hero with role
/// <see cref="Role.Tank"/> or <see cref="Role.Healer"/>. <see cref="Enemy"/> and <see cref="EnemyDifficulty"/> are the fight's
/// <see cref="FightOptions.Enemy"/> and <see cref="FightOptions.EnemyDifficulty"/>: the creature and the difficulty of each
/// training dummy. <see cref="ExternalHealingInterval"/> is the fight's <see cref="FightOptions.ExternalHealingInterval"/>: the
/// seconds from a hit to its restore in a sim of a hero with role <see cref="Role.Tank"/> and <see cref="IncomingDamage"/>.
/// In that sim <see cref="TargetError"/> reads external healing required in place of DPS (<see cref="TargetErrorMoments"/>).
/// <see cref="EnemyPattern"/> and <see cref="Pattern"/> are the fight's <see cref="FightOptions.EnemyPattern"/>
/// and <see cref="FightOptions.Pattern"/>, null for <see cref="DamagePattern.Default"/>.
/// </summary>
public sealed record SimSettings(int Iterations, double DurationSeconds, int TargetCount = 1, int FirstSeed = 1, int? DegreeOfParallelism = null,
    double LengthVariance = 0, bool HealthFollowsTime = true, double StartingSpirit = 0, bool Boss = true, DungeonProfile? Dungeon = null,
    bool ReactionDelays = true, double ProcReactionSeconds = SimSettings.DefaultProcReactionSeconds, double TargetError = 0, bool Deaths = true,
    IReadOnlyList<PartyMemberLine>? Party = null, bool IncomingDamage = false, int? Enemy = null,
    int EnemyDifficulty = FightOptions.DefaultEnemyDifficulty, double ExternalHealingInterval = ExternalHealing.DefaultInterval,
    bool EnemyPattern = false, DamagePattern? Pattern = null)
{
    /// <summary>SimulationCraft's player reaction_mean.</summary>
    public const double DefaultProcReactionSeconds = 0.3;

    [System.Text.Json.Serialization.JsonIgnore]
    public FightOptions Fight => new(LengthVariance, HealthFollowsTime, StartingSpirit, Boss, Dungeon, ReactionDelays, ProcReactionSeconds)
    {
        Deaths = Deaths,
        IncomingDamage = IncomingDamage,
        Enemy = Enemy,
        EnemyDifficulty = EnemyDifficulty,
        ExternalHealingInterval = ExternalHealingInterval,
        EnemyPattern = EnemyPattern,
        Pattern = Pattern ?? DamagePattern.Default,
    };

    /// <summary>
    /// The party's members besides the hero: the profile's <c>party_member</c> lines (<see cref="Party"/>; none for the
    /// line <c>party_member=none</c>), or with no such line and <see cref="IncomingDamage"/> the
    /// <see cref="StandardParty"/> of a hero with role <paramref name="heroRole"/>, or else none.
    /// </summary>
    public IReadOnlyList<PartyMemberLine> PartyFor(Role heroRole, string hero) =>
        Party ?? (IncomingDamage ? StandardParty.For(heroRole, hero) : []);

    /// <summary>
    /// <see cref="Fight"/> with the party of <see cref="PartyFor"/> for the hero of <paramref name="profile"/>, each member's
    /// Stamina and Armor the key's or else the hero's, as the build gives them.
    /// </summary>
    public FightOptions FightFor(SimcProfile profile)
    {
        var lines = PartyFor(GameHeroData.ByName(profile.Build.Hero)?.Role ?? Role.Dps, profile.Build.Hero);
        if (lines.Count == 0) return Fight;
        var hero = HeroImporter.Import(profile.Build);
        return Fight with { Party = [.. lines.Select(l => l.Resolve(hero.Stats.TotalStamina, profile.Build.Armor))] };
    }
}
