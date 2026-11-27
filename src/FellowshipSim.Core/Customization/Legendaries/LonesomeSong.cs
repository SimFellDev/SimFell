using FellowshipSim.Core.Heroes.Aeona;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 619: "When casting Oblivion, your Converging Timelines now grants +200% Cooldown Acceleration for 0.5
/// seconds." At each Oblivion, effect 2820 (CooldownRecovery Multiplicitive <c>Constants.SelfBuffCooldownRecoveryMultiplier</c>
/// for <c>Constants.SelfBuffDuration</c> s) in place of effect 3266. UNVERIFIED: no slice has it.
/// </summary>
public partial class LonesomeSong : Legendary
{
    public const int EffectId = 2820;

    public static readonly AuraDef Buff = AuraDef.Effect("Converging Timelines", EffectId, Constants.SelfBuffDuration,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, Constants.SelfBuffCooldownRecoveryMultiplier));

    public override void Bind(Hero hero)
    {
        if (hero is not Aeona aeona) return;
        aeona.ChronaSpent += (ctx, ability) =>
        {
            if (ability != aeona.Oblivion) return;
            var now = ctx.CurrentTime;
            aeona.Auras.Remove(Heroes.Aeona.Abilities.ConvergingTimelines.Buff, now);
            aeona.Auras.Apply(Buff, now);
        };
    }
}
