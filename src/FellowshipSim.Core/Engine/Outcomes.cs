using System.Numerics;

namespace FellowshipSim.Core.Engine;

public readonly record struct HitRequest(
    Hero Source,
    EnemyTarget? Target,
    int AbilityId,
    string AbilityName,
    double BaseDamage,
    bool CanCrit,
    double CritChance,
    double CritMultiplier,
    SimTime Time,
    double TickFraction = 1.0,
    bool? ForcedCrit = null);

public readonly record struct TickRequest(
    Hero Source,
    EnemyTarget? Target,
    int DamageLogId,
    string Name,
    SimTime Scheduled,
    double Fraction);

public readonly record struct EffectDurationRequest(
    Hero Source,
    EnemyTarget Target,
    int EffectLogId,
    double MinSeconds,
    double MaxSeconds);

public readonly record struct HitOutcome(bool IsCrit, SimTime LandingDelay = default, double Spread = 1.0, object? Token = null, bool Missed = false);

public interface IOutcomeSource
{
    bool RollProc(string procKey, double chance, SimulationContext ctx, EnemyTarget? target = null);

    IReadOnlyList<EnemyTarget> SelectTargets(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx);

    EnemyTarget? ChooseTarget(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx, EnemyTarget? preferred = null);

    IReadOnlyList<EnemyTarget> SelectApplicationTargets(int effectLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx) =>
        candidates;

    HitOutcome ResolveHit(in HitRequest hit, SimulationContext ctx);

    double Land(in HitRequest landed, HitOutcome outcome, SimulationContext ctx);

    SimTime TickAt(in TickRequest tick, SimulationContext ctx);

    double RollDuration(in EffectDurationRequest application, SimulationContext ctx);

    double RollDelay(double maxSeconds, SimulationContext ctx);

    void HitFinished(SimulationContext ctx);

    SimTime ReactionDelay(ReactionHold hold, ReactionDelays reactions, SimulationContext ctx);

    double LoggedHitAmount(int damageLogId, EnemyTarget target, SimulationContext ctx);

    IncomingHitOutcome ResolveIncomingHit(in IncomingHit hit, PartyMember member, in IncomingHitChances chances, SimulationContext ctx);

    double RollIncomingSpread(double spread, SimulationContext ctx);

    HealOutcome ResolveHeal(in HealRequest heal, SimulationContext ctx);

    bool RollAbsorbCrit(Absorb absorb, double chance, SimulationContext ctx);

    IReadOnlyList<PartyMember> SelectMembers(int healLogId, IReadOnlyList<PartyMember> candidates, double members, SimulationContext ctx) =>
        MemberRolls.Select(ctx.PartyRng, candidates, members);
}

public class RandomOutcomeSource : IOutcomeSource
{
    public const double DamageSpread = 0.10;

    private readonly SimulationRng _rng;

    public RandomOutcomeSource(SimulationRng rng)
    {
        _rng = rng;
    }

    public bool RollProc(string procKey, double chance, SimulationContext ctx, EnemyTarget? target = null) => _rng.Roll(chance);

    public virtual IReadOnlyList<EnemyTarget> SelectTargets(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx) => candidates;

    public virtual IReadOnlyList<EnemyTarget> SelectApplicationTargets(int effectLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx) =>
        candidates;

    public virtual EnemyTarget? ChooseTarget(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx, EnemyTarget? preferred = null) =>
        preferred ?? (candidates.Count == 0 ? null : candidates[(int)(_rng.NextDouble() * candidates.Count) % candidates.Count]);

    public virtual HitOutcome ResolveHit(in HitRequest hit, SimulationContext ctx)
    {
        if (hit.Target is { IsSleeping: true } left
            && !(left.HasDied && ctx.CurrentPeriodicEffect is { TicksAfterTargetDies: true } effect
                 && effect.DamageLogId == hit.AbilityId && effect.Target == left))
        {
            return new HitOutcome(false, Missed: true);
        }
        if (hit.ForcedCrit is { } forced) return new HitOutcome(forced);
        bool isCrit = hit.CanCrit && _rng.Roll(hit.CritChance);
        double spread = (1.0 - DamageSpread) + (_rng.NextDouble() * 2.0 * DamageSpread);
        return new HitOutcome(isCrit, SimTime.Zero, spread);
    }

    public double Land(in HitRequest landed, HitOutcome outcome, SimulationContext ctx)
    {
        if (landed.ForcedCrit.HasValue) return landed.BaseDamage * (outcome.IsCrit ? landed.CritMultiplier : 1.0);
        return landed.BaseDamage * ((outcome.IsCrit ? landed.CritMultiplier : 1.0) * outcome.Spread);
    }

    public SimTime TickAt(in TickRequest tick, SimulationContext ctx) => tick.Scheduled;

    public double RollDuration(in EffectDurationRequest application, SimulationContext ctx) =>
        application.MinSeconds + (_rng.NextDouble() * (application.MaxSeconds - application.MinSeconds));

    public double RollDelay(double maxSeconds, SimulationContext ctx) => _rng.NextDouble() * maxSeconds;

    public void HitFinished(SimulationContext ctx) { }

    public SimTime ReactionDelay(ReactionHold hold, ReactionDelays reactions, SimulationContext ctx) =>
        reactions.Delay(hold, _rng.NextDouble(), _rng.NextDouble());

    public virtual double LoggedHitAmount(int damageLogId, EnemyTarget target, SimulationContext ctx) => 0.0;

    public IncomingHitOutcome ResolveIncomingHit(in IncomingHit hit, PartyMember member, in IncomingHitChances chances, SimulationContext ctx) =>
        IncomingRolls.Outcome(ctx.PartyRng, chances);

    public double RollIncomingSpread(double spread, SimulationContext ctx) => IncomingRolls.Spread(ctx.PartyRng, spread);

    public HealOutcome ResolveHeal(in HealRequest heal, SimulationContext ctx) => HealRolls.Resolve(ctx.PartyRng, heal);

    public bool RollAbsorbCrit(Absorb absorb, double chance, SimulationContext ctx) => chance > 0 && ctx.PartyRng.Roll(chance);

    public virtual IReadOnlyList<PartyMember> SelectMembers(int healLogId, IReadOnlyList<PartyMember> candidates, double members, SimulationContext ctx) =>
        MemberRolls.Select(ctx.PartyRng, candidates, members);
}

public sealed class SimulationRng
{
    private ulong _s0, _s1, _s2, _s3;

    public SimulationRng(int seed = 42)
    {
        Seed(seed);
    }

    public SimulationRng(ulong seed)
    {
        Seed(seed);
    }

    public void Seed(int seed) => Seed((ulong)seed);

    public void Seed(ulong seed)
    {
        ulong x = seed;
        _s0 = SplitMix64(ref x);
        _s1 = SplitMix64(ref x);
        _s2 = SplitMix64(ref x);
        _s3 = SplitMix64(ref x);
    }

    public bool Roll(double chance) => NextDouble() < chance;

    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    private ulong NextUInt64()
    {
        ulong result = BitOperations.RotateLeft(_s1 * 5, 7) * 9;
        ulong t = _s1 << 17;
        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = BitOperations.RotateLeft(_s3, 45);
        return result;
    }

    public static ulong SeedHash(int seed)
    {
        ulong z = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + 0x9E3779B97F4A7C15UL);
        z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
        z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
        return z ^ (z >> 31);
    }

    private static ulong SplitMix64(ref ulong x)
    {
        ulong z = x += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
