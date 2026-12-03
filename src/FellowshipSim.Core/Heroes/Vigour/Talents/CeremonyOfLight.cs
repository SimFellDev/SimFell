using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class CeremonyOfLight : Talent
{
    public const int BuffEffectId = 2278;
    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.DamageReductionAoeDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.DamageReductionReductionMultiplier));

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
