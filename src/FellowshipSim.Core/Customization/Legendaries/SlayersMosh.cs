using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class SlayersMosh : Legendary
{
    public const int DebuffEffectId = 2250;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect("Slayer's Mosh", DebuffEffectId,
        t.Of<Tuning>().MoveToLocationAoeDamageTalentTargetExtraInkDamageDuration));

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<LeapSmash>() is not { } leapSmash) return;
        leapSmash.Smashed += (ctx, struck) =>
        {
            for (var i = 0; i < struck.Count; i++) struck[i].Auras.Apply(Debuff, ctx.CurrentTime);
        };
        hero.TargetDamageMultipliers.Add((target, now) => target.Auras.HasAura(Debuff, now) ? Tuned.MoveToLocationAoeDamageTalentTargetExtraInkDamageIncomingDamageScaler : 1.0);
    }
}
