using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 393: "Your Circle of Light creates a persistent area on the ground, causing all players standing in it to take 10%
/// reduced damage. After 5 seconds, the area erupts in light, as a second Circle of Light of 50% power heals players in the
/// area." Tuning <c>DamageReduction.AoeDuration</c> 5, <c>ReductionMultiplier</c> 0.9 and <c>SecondPulseHealingMultiplier</c>
/// 0.5; effect 2278 "Ceremony of Light" on the members in the area.
/// </summary>
public partial class CeremonyOfLight : Talent
{
    public const int BuffEffectId = 2278;
    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.DamageReductionAoeDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.DamageReductionReductionMultiplier));

    /// <summary>
    /// The mean count of members the second pulse heals. Combat logs: 2.996 over the 901 casts of the 24 Vigour slices of the
    /// patch with a second pulse, 4.9 to 5.1 s after the cast; 2.947 in 1cAfr4DvZKzMqV76 fight 10 and 3.468 in
    /// Prvc4XmbdHBaVRKy fight 12 (<c>data/research/tank-healer/wp15-vigour/members.txt</c>).
    /// </summary>
    public const double SecondPulseMembers = 2.996;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var circle = ((Vigour)hero).CircleOfLight;
        circle.Placed += (ctx, members) =>
        {
            foreach (var member in members) hero.ApplyMemberAura(member, Buff, ctx.CurrentTime);
            ctx.Schedule(SimTime.FromSeconds(Constants.DamageReductionAoeDuration), c =>
                circle.Pulse(c, CircleOfLight.Constants.HealIntellectCoefficient * Constants.DamageReductionSecondPulseHealingMultiplier, SecondPulseMembers),
                "Ceremony of Light");
        };
    }
}
