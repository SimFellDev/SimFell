using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Talents;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Helena.Talents;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;
using FellowshipSim.Core.Heroes.Meiko.Talents;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;
using FellowshipSim.Core.Heroes.Sylvie.Talents;
using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Heroes.Xavian.Abilities;
using FellowshipSim.Core.Heroes.Xavian.Talents;

namespace FellowshipSim.Engine.Replay;

public static class ProcEvidence
{
    public const double FollowingEarlyFactor = 0.75, FollowingLateFactor = 1.5;

    private const double FullResourceMargin = 0.5;

    private const double RiseShareOfGain = 0.7, GainSlackShare = 0.3;

    private const int EmeraldJudgementDelayFrames = 2;

    public sealed record Evidence(ProcKey ProcKey, int LogId, double DelaySeconds = 0.0, double MinDelaySeconds = 0.0, int StackJump = 0,
        int FollowingHits = 0, double FollowingSpacingSeconds = 0.0, double FollowingSlackSeconds = 0.0, ResourceDef? Resource = null, double ResourceGain = 0.0,
        Func<Hero, SimTime, double>? ResourceRegen = null, Func<Hero, int, double>? ResourceSpent = null, int ResourceGainsAtOnce = 1,
        IReadOnlyList<int>? HitTypes = null, int StackLossLogId = 0, bool StackLoss = true,
        bool ReservesHit = false, int NotCausedByAbilityId = 0, bool EnemyDebuffApplied = false, bool AnyEnemy = false, double QuietBeforeSeconds = 0.0,
        bool EachHitProves = false, bool StrikesProofEnemy = false);

    public static readonly Evidence[] All =
    [
        new(Hero.SpiritRefundProc, Hero.RisingSpirit.LogId),
        new(UndyingHeart.ProcKey, UndyingHeart.Buff.LogId),
        new(EmeraldJudgement.ProcKey, LogIds.Effect(EmeraldJudgement.DamageEffectId),
            DelaySeconds: EmeraldJudgementDelayFrames * PeriodicEffect.ServerFrameSeconds, MinDelaySeconds: -EmeraldJudgementDelayFrames * PeriodicEffect.ServerFrameSeconds),
        new(DragonboneDice.ProcKey, DragonboneDice.Buff.LogId),
        new(VengefulSoul.ProcKey, VengefulSoul.Buff.LogId),
        new(HiddenPower.ProcKey, HiddenPower.Stack.LogId),
        new(InspiredAllegiance.ProcKey, InspiredAllegiance.Buff.LogId),
        new(Kindling.ProcKey, LogIds.Effect(Kindling.DamageEffectId), DelaySeconds: 0.45, MinDelaySeconds: -PeriodicEffect.ServerFrameSeconds,
            EnemyDebuffApplied: true),
        new(DiamondStrike.ProcKey, LogIds.Effect(DiamondStrike.DamageEffectId), DelaySeconds: 1.0),
        new(RubyStorm.ProcKey, LogIds.Effect(RubyStorm.DamageEffectId), DelaySeconds: 1.0),

        new(Gunde.FeatherProcKey, OwedInBlood.Buff.LogId),
        new(BleedingHearts.ProcKey, HeartSplitter.AbilityId, DelaySeconds: 0.4, MinDelaySeconds: 0.15),
        new(DeathsArc.ProcKey, DeathsArc.Buff.LogId),
        new(GrimHarvest.ProcKey, GrimHarvest.Buff.LogId),
        new(AncestralInstinct.ProcKey, AncestralInstinct.Buff.LogId),

        new(BurstingSwallows.ProcKey, LogIds.Effect(BurstingIce.PulseEffectId)),
        new(Avalanche.ProcKey, IceComet.DamageId, DelaySeconds: 0.25, MinDelaySeconds: 0.1),
        new(Avalanche.SecondProcKey, IceComet.DamageId, DelaySeconds: 0.42, MinDelaySeconds: 0.1),
        new(ColdShower.ProcKey, IceComet.DamageId, DelaySeconds: ColdShower.ImpactDelaySeconds + PeriodicEffect.ServerFrameSeconds,
            MinDelaySeconds: ColdShower.ImpactDelaySeconds - PeriodicEffect.ServerFrameSeconds),
        new(FrostweaversWrath.ProcKey, FrostweaversWrath.Buff.LogId),
        new(SoulfrostTorrent.ProcKey, SoulfrostTorrent.Buff.LogId),
        new(CoalescingFrost.DoubleStackProc, LogIds.Effect(CoalescingFrost.DebuffEffectId), StackJump: 2),

        new(PyrophibianFrenzy.ProcKey, LogIds.Effect(FireFrogAttack.DamageEffectId), DelaySeconds: 1.35, MinDelaySeconds: 1.15,
            FollowingHits: FireFrogs.BaseAttacksPerFrog + FrogSquad.ExtraAttacks - 1, FollowingSpacingSeconds: FireFrogs.AttackIntervalSeconds),
        new(FireFrogs.ConjuredProcKey, LogIds.Effect(FireFrogAttack.DamageEffectId), DelaySeconds: 2.8, MinDelaySeconds: 1.5,
            FollowingHits: FireFrogs.BaseAttacksPerFrog + FrogSquad.ExtraAttacks - 1, FollowingSpacingSeconds: FireFrogs.AttackIntervalSeconds),
        new(Pyromania.TargetProcKey, LogIds.Effect(EngulfingFlamesDot.EffectId), StackJump: 1),
        new(ReignOfFire.ProcKey, ReignOfFire.Buff.LogId),
        new(SpontaneousCombustion.SearingBlazeProcKey, LogIds.Effect(SearingBlazeDot.EffectId), DelaySeconds: 0.35, MinDelaySeconds: -0.35,
            HitTypes: [ReplayScriptBuilder.HitTypeGrievousCrit]),
        new(SpontaneousCombustion.EngulfingFlamesProcKey, LogIds.Effect(EngulfingFlamesDot.EffectId), DelaySeconds: 0.35, MinDelaySeconds: -0.35,
            HitTypes: [ReplayScriptBuilder.HitTypeGrievousCrit]),

        new(Schism.SkullCrusherProcKey, Schism.SkullCrusherBuff.LogId),
        new(Schism.HammerStormProcKey, Schism.HammerStormBuff.LogId),
        new(KillEmAll.ProcKey, KillEmAll.Buff.LogId),
        new(ExecutionersGrin.ProcKey, ExecutionersGrin.Buff.LogId),
        new(ThemBones.ProcKey, SkullCrusher.AbilityId, DelaySeconds: 0.1, HitTypes: [ReplayScriptBuilder.HitTypeGrievousCrit]),
        new(BloodAndThunder.ProcKey, LogIds.Effect(ChainLightning.DamageEffectId),
            DelaySeconds: 0.55, MinDelaySeconds: 0.45,
            FollowingHits: ChainLightning.Constants.MaxNumOfTargets + Thunderstruck.ExtraBounces - 1, FollowingSpacingSeconds: ChainLightning.Constants.TimeBetweenTargets,
            FollowingSlackSeconds: PeriodicEffect.ServerFrameSeconds / 2, AnyEnemy: true, QuietBeforeSeconds: 0.1),
        new(AceOfSpades.ProcKey, LogIds.Effect(ChainLightning.DamageEffectId),
            DelaySeconds: 0.55, MinDelaySeconds: 0.45,
            FollowingHits: ChainLightning.Constants.MaxNumOfTargets + Thunderstruck.ExtraBounces - 1, FollowingSpacingSeconds: ChainLightning.Constants.TimeBetweenTargets,
            FollowingSlackSeconds: PeriodicEffect.ServerFrameSeconds / 2, QuietBeforeSeconds: 0.1),

        new(PerfectStorm.ProcKey, PerfectStorm.DamageId, DelaySeconds: 0.45, MinDelaySeconds: 0.35),
        new(ShatteringObelisk.ProcKey, ShatteringObelisk.PulseLogId),

        new(VenomousDelight.ProcKey, 0, Resource: Mara.Energy, ResourceGain: VenomousDelight.Constants.EnergyAdded,
            ResourceRegen: (hero, now) => ((Mara)hero).EnergyRate(now), ResourceSpent: (hero, abilityId) => ((Mara)hero).EnergySpentBy(abilityId),
            ResourceGainsAtOnce: 2),
        new(CausticWounds.ProcKey, LogIds.Effect(CausticPoison.EffectId)),
        new(Hemotoxin.ProcKey, LogIds.Effect(Hemotoxin.PoisonEffectId), StackJump: 1),
        new(CorrosiveSpill.ProcKey, LogIds.Effect(CorrosiveSpill.DamageEffectId), DelaySeconds: 1.6, MinDelaySeconds: 0.8),
        new(SeethingBurst.ProcKey, LogIds.Effect(SeethingBurst.DamageEffectId)),
        new(FromTheShadows.ProcKey, QueensFang.AbilityId, DelaySeconds: 0.5),

        new(LunarlightSalvo.ProcKey, LogIds.Effect(LunarlightSalvo.DamageEffectId), StackLossLogId: LunarlightMark.Debuff.LogId,
            ReservesHit: true),
        new(LunarlightSalvo.KeptMarkProcKey, LogIds.Effect(LunarlightSalvo.DamageEffectId), StackLossLogId: LunarlightMark.Debuff.LogId,
            StackLoss: false, ReservesHit: true),
        new(LunarlightSalvo.EruptProcKey, LogIds.Effect(LunarlightSalvo.EruptEffectId), DelaySeconds: 0.1, MinDelaySeconds: -0.01),
        new(LunarlightMark.TargetProcKey, LunarlightMark.Debuff.LogId, StackJump: 1),
        new(Elarion.RefundMarkTargetProcKey, LunarlightMark.Debuff.LogId, StackJump: 1),
        new(CelestialShot.ImpetusProcKey, CelestialShot.Impetus.LogId),
        new(FocusedExpanse.ProcKey, FocusedExpanse.Buff.LogId),
        new(ResurgentWinds.ProcKey, ResurgentWinds.Buff.LogId, NotCausedByAbilityId: LunarlightMark.AbilityId),
        new(StarstrikersAscent.ProcKey, ImpendingHeartseeker.Buff.LogId),
        new(StarfallVolley.ArrowProcKey, StarfallVolley.AbilityId, DelaySeconds: 1.5, MinDelaySeconds: -0.15, ReservesHit: true),
        new(LethalShots.ProcKey, HighwindArrow.AbilityId, DelaySeconds: 0.5, HitTypes: [ReplayScriptBuilder.HitTypeGrievousCrit]),

        new(SproutingNettles.ProcKey, SproutingNettles.Buff.LogId),

        new(SunStrike.ProcKey, Xavian.SwiftReprieval.LogId),
        new(BlindingSlash.ProcKey, Xavian.SwiftReprieval.LogId),
        new(Omnistrike.ProcKey, Xavian.SwiftReprieval.LogId),
        new(GoldenHour.ProcKey, GoldenHour.Buff.LogId),
        new(SunsVerdict.ProcKey, SunsVerdict.Buff.LogId),
        new(SolarGlare.ProcKey, SolarBlades.AbilityId, DelaySeconds: 0.1, HitTypes: [ReplayScriptBuilder.HitTypeGrievousCrit]),
        new(Core.Heroes.Xavian.Abilities.Attack.AvoidedProcKey, Core.Heroes.Xavian.Abilities.Attack.AbilityId, DelaySeconds: 0.05,
            HitTypes: [ReplayScriptBuilder.HitTypeMiss, ReplayScriptBuilder.HitTypeDodge]),
        new(VanguardOfVengeance.CounterAttackProcKey, LogIds.Effect(VanguardOfVengeance.CounterAttackEffectId), EachHitProves: true),
        new(VanguardOfVengeance.StackProcKey, VanguardOfVengeance.Buff.LogId),
        new(HallowedShield.ProcKey, HallowedShield.Buff.LogId),
        new(Xavian.SolarisProcKey, Xavian.SolarisLogId),
        new(AuraOfSolace.PulseProcKey, LogIds.Effect(AuraOfSolace.DamageEffectId)),

        new(Core.Heroes.Vigour.Talents.BeaconInTheDark.ProcKey, Core.Heroes.Vigour.Talents.BeaconInTheDark.Buff.LogId),
        new(Core.Heroes.Vigour.Talents.ExpansiveMind.ProcKey, Core.Heroes.Vigour.Talents.ExpansiveMind.Buff.LogId),
        new(Core.Heroes.Vigour.Abilities.DawnbreakerOrb.OrbHitProcKey, Core.Heroes.Vigour.Abilities.DawnbreakerOrb.AbilityId,
            DelaySeconds: 0.05, MinDelaySeconds: -0.05, EachHitProves: true, AnyEnemy: true, ReservesHit: true, StrikesProofEnemy: true),

        new(ShieldThrow.BounceProcKey, ShieldThrow.AbilityId, DelaySeconds: 0.4, MinDelaySeconds: -0.1, ReservesHit: true),
        new(ShieldThrow.FirstHitProcKey, ShieldThrow.AbilityId, DelaySeconds: 0.3, MinDelaySeconds: -0.15, ReservesHit: true, QuietBeforeSeconds: 0.2),
        new(FellowshipSim.Core.Heroes.Helena.Abilities.Attack.AvoidedProcKey, FellowshipSim.Core.Heroes.Helena.Abilities.Attack.AbilityId,
            DelaySeconds: 0.05, HitTypes: [ReplayScriptBuilder.HitTypeMiss, ReplayScriptBuilder.HitTypeDodge]),
        new(TheBestDefense.ProcKey, TheBestDefense.Buff.LogId),
        new(PunishingStrikes.ProcKey, PunishingStrikes.Buff.LogId),
        new(SecondWind.ProcKey, SecondWind.Buff.LogId),
        new(UnscarredSoul.ProcKey, LogIds.Effect(UnscarredSoul.ReflectEffectId), ReservesHit: true),
        new(SwordAndBoard.ProcKey, HoldTheLine.Empowered.LogId, NotCausedByAbilityId: HoldTheLine.AbilityId),

        new(Quickening.ProcKey, Quickening.Buff.LogId),
    ];

    private static readonly Dictionary<ProcKey, Evidence> ByKey = All.ToDictionary(e => e.ProcKey);

    public static Evidence? For(ProcKey procKey) => ByKey.GetValueOrDefault(procKey);

    public const double ResourceEvidenceWindowSeconds = 1.5;

    public static IEnumerable<ProvenProc> Times(ReplayScript script, Evidence evidence, Hero hero)
    {
        var player = script.Player.Id;
        if (evidence.Resource != null)
        {
            foreach (var rise in ResourceRises(script.Observations.Resources.OrderBy(r => r.Time).ToList(), evidence, hero))
            {
                var regenPerSecond = evidence.ResourceRegen?.Invoke(hero, SimTime.FromSeconds(rise.From)) ?? 0.0;
                if (ResourceGains(rise, evidence, regenPerSecond) > 0) yield return new ProvenProc(rise.From, null);
            }
            yield break;
        }
        var debuffs = script.Observations.Auras.Where(a => a.AbilityId == evidence.LogId && a.Source.Id == player && a.Target.Id != player);
        if (evidence.EnemyDebuffApplied)
        {
            foreach (var debuff in debuffs.Where(a => a.Type is LogAuraType.ApplyDebuff or LogAuraType.RefreshDebuff).OrderBy(a => a.Time)) yield return new ProvenProc(debuff.Time, debuff.Target);
            yield break;
        }
        if (evidence.StackJump > 0)
        {
            foreach (var group in debuffs.GroupBy(a => a.Target))
            {
                foreach (var gains in StackChanges(group).Gains.GroupBy(g => g.Event.Time))
                {
                    if (gains.Sum(g => g.Added) >= evidence.StackJump) yield return new ProvenProc(gains.Key, group.Key);
                }
            }
            yield break;
        }
        var auras = script.Observations.Auras.Where(a => a.AbilityId == evidence.LogId && a.Target.Id == player && a.Source.Id == player).ToList();
        if (auras.Count > 0)
        {
            foreach (var gain in auras.Where(a => a.IsGain && (evidence.NotCausedByAbilityId == 0 || a.ExtraAbilityId != evidence.NotCausedByAbilityId))
                         .OrderBy(a => a.Time))
            {
                yield return new ProvenProc(gain.Time, null);
            }
            yield break;
        }
        var groupEnd = double.NegativeInfinity;
        foreach (var hit in script.Observations.Damage.Where(d => d.AbilityId == evidence.LogId).OrderBy(d => d.Time))
        {
            if (hit.Time <= groupEnd && !evidence.EachHitProves) continue;
            groupEnd = hit.Time + PeriodicEffect.ServerFrameSeconds
                       + evidence.FollowingHits * (FollowingLateFactor * evidence.FollowingSpacingSeconds + evidence.FollowingSlackSeconds);
            yield return new ProvenProc(hit.Time, hit.Target);
        }
    }

    public static List<ResourceRise> ResourceRises(IReadOnlyList<LogResourceSnapshot> readings, Evidence evidence, Hero hero)
    {
        var rises = new List<ResourceRise>();
        var log = LogResources.All.FirstOrDefault(r => r.Resource == evidence.Resource);
        if (log == null) return rises;
        var type = log.LogResourceType.ToString();
        var max = evidence.Resource!.Max;
        LogResourceSnapshot? previous = null;
        var previousAmount = 0.0;
        foreach (var reading in readings)
        {
            if (!reading.Resources.TryGetValue(type, out var value)) continue;
            var amount = log.EngineAmount(value);
            if (previous != null && reading.Time - previous.Time <= ResourceEvidenceWindowSeconds && previousAmount < max - FullResourceMargin)
            {
                var fromCast = previous.Event == LogEventType.Cast && previous.Activation;
                var spent = fromCast && previous.AbilityId is { } abilityId ? evidence.ResourceSpent?.Invoke(hero, abilityId) ?? 0.0 : 0.0;
                var rise = amount - previousAmount + spent;
                if (rise >= RiseShareOfGain * evidence.ResourceGain) rises.Add(new ResourceRise(previous.Time, reading.Time, rise, fromCast, amount >= max - FullResourceMargin));
            }
            previous = reading;
            previousAmount = amount;
        }
        return rises;
    }

    public static int ResourceGains(ResourceRise rise, Evidence evidence, double regenPerSecond)
    {
        var excess = rise.Amount - regenPerSecond * (rise.To - rise.From);
        var slack = GainSlackShare * evidence.ResourceGain;
        if (rise.ToMaximum) return excess >= evidence.ResourceGain - slack ? 1 : 0;
        var gains = (int)Math.Round(excess / evidence.ResourceGain);
        return gains <= evidence.ResourceGainsAtOnce && Math.Abs(excess - gains * evidence.ResourceGain) <= slack ? Math.Max(gains, 0) : 0;
    }

    public readonly record struct ResourceRise(double From, double To, double Amount, bool FromCast, bool ToMaximum);

    public static AuraStackChanges StackChanges(IEnumerable<LogAura> events)
    {
        var stacks = 0;
        var gains = new List<StackGain>();
        var losses = new List<double>();
        foreach (var aura in events.OrderBy(a => a.Time))
        {
            var now = aura.Type is LogAuraType.RemoveDebuff or LogAuraType.RemoveBuff ? 0 : aura.Stack ?? (aura.IsGain ? Math.Max(stacks, 1) : stacks);
            if (aura.IsGain && now > stacks) gains.Add(new StackGain(aura, now - stacks));
            if (aura.IsLoss && now < stacks) losses.Add(aura.Time);
            stacks = now;
        }
        return new AuraStackChanges(gains, losses);
    }
}
