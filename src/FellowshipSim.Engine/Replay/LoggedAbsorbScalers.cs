using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Talents;
using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Talents;
using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The consumption scaler of each absorb the engine has a model of, by log ID, as its class applies it: the scaler of an
/// absorb of another caster's on the hero, which the replay takes from the log (<see cref="AbsorbCritReading"/>).
/// </summary>
public static class LoggedAbsorbScalers
{
    private static readonly Dictionary<int, double> ByLogId = new()
    {
        [LogIds.Effect(HoldTheLine.BarrierEffectId)] = HoldTheLine.BarrierLoggedConsumptionScaler,
        [LogIds.Effect(SolarShield.BuffEffectId)] = SolarShield.Constants.IncomingDamageMultiplier,
        [LogIds.Effect(LuminousBarrier.AbsorbEffectId)] = LuminousBarrier.ConsumptionScaler,
        [LogIds.Effect(MeticulousRunesmith.AbsorbEffectId)] = MeticulousRunesmith.Constants.AbsorbConsumptionScaler,
        [LogIds.Effect(NaturalProtector.AbsorbEffectId)] = NaturalProtector.Constants.TargetAbsorbAbsorbDamageMitigation,
        [LogIds.Effect(OblivionsEmbrace.AbsorbEffectId)] = OblivionsEmbrace.Constants.AbsorbConsumptionScaler,
        [LogIds.Effect(UnyieldingBloom.AbsorbEffectId)] = UnyieldingBloom.Constants.DamageScaler,
        [LogIds.Effect(TheDragon.AbsorbEffectId)] = TheDragon.ConsumptionScaler,
        [LogIds.Effect(Emerald.SentinelsBastionEffectId)] = Emerald.SentinelsBastionConsumptionScaler,
        [LogIds.Effect(Emerald.SentinelsBastionIIEffectId)] = Emerald.SentinelsBastionConsumptionScaler,
    };

    /// <summary>The absorb's consumption scaler; null for an absorb the engine has no model of.</summary>
    public static double? Of(int logId) => ByLogId.TryGetValue(logId, out double scaler) ? scaler : null;
}
