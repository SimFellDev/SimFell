using System.Text.Json;

namespace FellowshipSim.Engine.Replay;

internal static class RawEventNames
{
    public static readonly JsonEncodedText Timestamp = JsonEncodedText.Encode(FellowshipLogsFields.Timestamp);
    public static readonly JsonEncodedText Type = JsonEncodedText.Encode(RawFightFile.EventType);
    public static readonly JsonEncodedText SourceId = JsonEncodedText.Encode(RawFightFile.EventSourceId);
    public static readonly JsonEncodedText TargetId = JsonEncodedText.Encode(RawFightFile.EventTargetId);
    public static readonly JsonEncodedText SourceInstance = JsonEncodedText.Encode(RawFightFile.EventSourceInstance);
    public static readonly JsonEncodedText TargetInstance = JsonEncodedText.Encode(RawFightFile.EventTargetInstance);
    public static readonly JsonEncodedText AttackerId = JsonEncodedText.Encode(RawFightFile.EventAttackerId);
    public static readonly JsonEncodedText AttackerInstance = JsonEncodedText.Encode(RawFightFile.EventAttackerInstance);
    public static readonly JsonEncodedText AbilityGameId = JsonEncodedText.Encode(RawFightFile.EventAbilityGameId);
    public static readonly JsonEncodedText SourceResources = JsonEncodedText.Encode(RawFightFile.EventSourceResources);
    public static readonly JsonEncodedText TargetResources = JsonEncodedText.Encode(RawFightFile.EventTargetResources);
    public static readonly JsonEncodedText HitType = JsonEncodedText.Encode(RawFightFile.EventHitType);
    public static readonly JsonEncodedText Amount = JsonEncodedText.Encode(RawFightFile.EventAmount);
    public static readonly JsonEncodedText UnmitigatedAmount = JsonEncodedText.Encode(RawFightFile.EventUnmitigatedAmount);
    public static readonly JsonEncodedText Mitigated = JsonEncodedText.Encode(RawFightFile.EventMitigated);
    public static readonly JsonEncodedText Absorbed = JsonEncodedText.Encode(RawFightFile.EventAbsorbed);
    public static readonly JsonEncodedText Blocked = JsonEncodedText.Encode(RawFightFile.EventBlocked);
    public static readonly JsonEncodedText Overkill = JsonEncodedText.Encode(RawFightFile.EventOverkill);
    public static readonly JsonEncodedText Tick = JsonEncodedText.Encode(RawFightFile.EventTick);
    public static readonly JsonEncodedText Fake = JsonEncodedText.Encode(RawFightFile.EventFake);
    public static readonly JsonEncodedText Activation = JsonEncodedText.Encode(RawFightFile.EventActivation);
    public static readonly JsonEncodedText Melee = JsonEncodedText.Encode(RawFightFile.EventMelee);
    public static readonly JsonEncodedText Overheal = JsonEncodedText.Encode(RawFightFile.EventOverheal);
    public static readonly JsonEncodedText Absorb = JsonEncodedText.Encode(RawFightFile.EventAbsorb);
    public static readonly JsonEncodedText Stack = JsonEncodedText.Encode(RawFightFile.EventStack);
    public static readonly JsonEncodedText Duration = JsonEncodedText.Encode(RawFightFile.EventDuration);
    public static readonly JsonEncodedText ExtraAbilityGameId = JsonEncodedText.Encode(RawFightFile.EventExtraAbilityGameId);
    public static readonly JsonEncodedText Affixes = JsonEncodedText.Encode(FellowshipLogsFields.Affixes);
    public static readonly JsonEncodedText Level = JsonEncodedText.Encode(FellowshipLogsFields.Level);
    public static readonly JsonEncodedText GameMode = JsonEncodedText.Encode(FellowshipLogsFields.GameMode);

    public static readonly JsonEncodedText UnitHitPoints = JsonEncodedText.Encode(RawFightFile.UnitHitPoints);
    public static readonly JsonEncodedText UnitMaxHitPoints = JsonEncodedText.Encode(RawFightFile.UnitMaxHitPoints);
    public static readonly JsonEncodedText UnitAbsorb = JsonEncodedText.Encode(RawFightFile.UnitAbsorb);
    public static readonly JsonEncodedText UnitPositionX = JsonEncodedText.Encode(FellowshipLogsFields.PositionX);
    public static readonly JsonEncodedText UnitPositionY = JsonEncodedText.Encode(FellowshipLogsFields.PositionY);
    public static readonly JsonEncodedText UnitResources = JsonEncodedText.Encode(RawFightFile.UnitResources);

    public static readonly JsonEncodedText ResourceType = JsonEncodedText.Encode(RawFightFile.ResourceType);
    public static readonly JsonEncodedText ResourceAmount = JsonEncodedText.Encode(RawFightFile.ResourceAmount);
    public static readonly JsonEncodedText ResourceMax = JsonEncodedText.Encode(RawFightFile.ResourceMax);

    public static readonly JsonEncodedText DamageEvent = JsonEncodedText.Encode(LogEventTypes.Damage);
    public static readonly JsonEncodedText HealEvent = JsonEncodedText.Encode(LogEventTypes.Heal);
    public static readonly JsonEncodedText AbsorbedEvent = JsonEncodedText.Encode(RawFightFile.Absorbed);
    public static readonly JsonEncodedText CastEvent = JsonEncodedText.Encode(LogEventTypes.Cast);
    public static readonly JsonEncodedText BeginCastEvent = JsonEncodedText.Encode(LogEventTypes.BeginCast);
    public static readonly JsonEncodedText ApplyBuffEvent = JsonEncodedText.Encode(LogAuraTypes.ApplyBuff);
    public static readonly JsonEncodedText ApplyBuffStackEvent = JsonEncodedText.Encode(LogAuraTypes.ApplyBuffStack);
    public static readonly JsonEncodedText RemoveBuffEvent = JsonEncodedText.Encode(LogAuraTypes.RemoveBuff);
    public static readonly JsonEncodedText RemoveBuffStackEvent = JsonEncodedText.Encode(LogAuraTypes.RemoveBuffStack);
    public static readonly JsonEncodedText RefreshBuffEvent = JsonEncodedText.Encode(LogAuraTypes.RefreshBuff);
    public static readonly JsonEncodedText ApplyDebuffEvent = JsonEncodedText.Encode(LogAuraTypes.ApplyDebuff);
    public static readonly JsonEncodedText ApplyDebuffStackEvent = JsonEncodedText.Encode(LogAuraTypes.ApplyDebuffStack);
    public static readonly JsonEncodedText RemoveDebuffEvent = JsonEncodedText.Encode(LogAuraTypes.RemoveDebuff);
    public static readonly JsonEncodedText RemoveDebuffStackEvent = JsonEncodedText.Encode(LogAuraTypes.RemoveDebuffStack);
    public static readonly JsonEncodedText RefreshDebuffEvent = JsonEncodedText.Encode(LogAuraTypes.RefreshDebuff);
    public static readonly JsonEncodedText BeginChannelEvent = JsonEncodedText.Encode(LogEventTypes.BeginChannel);
    public static readonly JsonEncodedText EndChannelEvent = JsonEncodedText.Encode(LogEventTypes.EndChannel);
    public static readonly JsonEncodedText DeathEvent = JsonEncodedText.Encode(RawFightFile.Death);
    public static readonly JsonEncodedText ResurrectEvent = JsonEncodedText.Encode(RawFightFile.Resurrect);
    public static readonly JsonEncodedText CombatantInfoEvent = JsonEncodedText.Encode(RawFightFile.CombatantInfo);
    public static readonly JsonEncodedText DungeonStartEvent = JsonEncodedText.Encode(RawFightFile.DungeonStart);
}
