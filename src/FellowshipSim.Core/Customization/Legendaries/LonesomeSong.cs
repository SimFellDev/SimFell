using FellowshipSim.Core.Heroes.Aeona;

namespace FellowshipSim.Core.Customization.Legendaries;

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
