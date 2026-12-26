using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class CeremonyOfLight : Talent
{
    public const int BuffEffectId = 2278;
    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId, t.Of<Tuning>().DamageReductionAoeDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().DamageReductionReductionMultiplier)));

    public const double SecondPulseMembers = 2.996;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var circle = ((Vigour)hero).CircleOfLight;
        circle.Placed += (ctx, members) =>
        {
            foreach (var member in members) hero.ApplyMemberAura(member, Buff, ctx.CurrentTime);
            ctx.Schedule(SimTime.FromSeconds(Tuned.DamageReductionAoeDuration), c =>
                circle.Pulse(c, circle.Tuned.HealIntellectCoefficient * Tuned.DamageReductionSecondPulseHealingMultiplier, Tuned.SecondPulseMembers),
                "Ceremony of Light");
        };
    }
}
