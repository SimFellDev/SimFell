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
    bool RollProc(ProcKey procKey, double chance, SimulationContext ctx, EnemyTarget? target = null);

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

    double RollDeathPrevention(double lowest, double highest, SimulationContext ctx) => lowest + (ctx.PartyRng.NextDouble() * (highest - lowest));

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

    public bool RollProc(ProcKey procKey, double chance, SimulationContext ctx, EnemyTarget? target = null) => _rng.Roll(chance);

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
        var isCrit = hit.CanCrit && _rng.Roll(hit.CritChance);
        var spread = (1.0 - DamageSpread) + (_rng.NextDouble() * 2.0 * DamageSpread);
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
    public const ulong DefaultSeed = 42;

    public const int DoubleShift = 11;

    public const int DoubleMantissaBits = 53;

    public const double DoubleUnit = 1.0 / (1UL << DoubleMantissaBits);

    public const ulong SplitMixIncrement = 0x9E3779B97F4A7C15UL;

    public const ulong SplitMixFirstMultiplier = 0xBF58476D1CE4E5B9UL;

    public const ulong SplitMixSecondMultiplier = 0x94D049BB133111EBUL;

    public const int SplitMixFirstShift = 30;

    public const int SplitMixSecondShift = 27;

    public const int SplitMixFinalShift = 31;

    private const ulong ScrambleMultiplier = 5;

    private const int ScrambleRotation = 7;

    private const ulong ScrambleFinalMultiplier = 9;

    private const int StateShift = 17;

    private const int StateRotation = 45;

    private ulong _state0, _state1, _state2, _state3;

    public SimulationRng(ulong seed = DefaultSeed)
    {
        Seed(seed);
    }

    public SimulationRng(FightSeed seed)
    {
        Seed(seed);
    }

    public void Seed(FightSeed seed)
    {
        var (high, low) = seed;
        _state0 = SplitMix64(ref low);
        _state1 = SplitMix64(ref high) ^ SplitMix64(ref low);
        _state2 = SplitMix64(ref low);
        _state3 = SplitMix64(ref high);
    }

    public void Seed(ulong seed)
    {
        var state = seed;
        _state0 = SplitMix64(ref state);
        _state1 = SplitMix64(ref state);
        _state2 = SplitMix64(ref state);
        _state3 = SplitMix64(ref state);
    }

    public bool Roll(double chance) => NextDouble() < chance;

    public double NextDouble() => (NextUInt64() >> DoubleShift) * DoubleUnit;

    private ulong NextUInt64()
    {
        var result = BitOperations.RotateLeft(_state1 * ScrambleMultiplier, ScrambleRotation) * ScrambleFinalMultiplier;
        var shifted = _state1 << StateShift;
        _state2 ^= _state0;
        _state3 ^= _state1;
        _state1 ^= _state2;
        _state0 ^= _state3;
        _state2 ^= shifted;
        _state3 = BitOperations.RotateLeft(_state3, StateRotation);
        return result;
    }

    private static ulong SplitMix64(ref ulong state) => Mix(state += SplitMixIncrement);

    public static ulong Mix(ulong mixed)
    {
        mixed = (mixed ^ (mixed >> SplitMixFirstShift)) * SplitMixFirstMultiplier;
        mixed = (mixed ^ (mixed >> SplitMixSecondShift)) * SplitMixSecondMultiplier;
        return mixed ^ (mixed >> SplitMixFinalShift);
    }
}
