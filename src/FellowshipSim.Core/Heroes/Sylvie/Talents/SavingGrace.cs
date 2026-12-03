namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class SavingGrace : Talent
{
    public const int BuffEffectId = 3133;
    public const int ExhaustedEffectId = 3134;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, TalentDuration);
    public static readonly AuraDef Exhausted = AuraDef.Effect("Saving Grace: Exhausted", ExhaustedEffectId, Constants.TalentButterflyHealLowHealthBuffCooldown);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        sylvie.FlutterflyHealed += (ctx, member, _) =>
        {
            var now = ctx.CurrentTime;
            if (member.Health.Share > Constants.HealthPercentToTrigger || member.Actor.Auras.HasAura(Exhausted, now)) return;
            member.Actor.Auras.Apply(Buff, now);
            member.Actor.Auras.Apply(Exhausted, now);
        };
        double Grace(PartyMember member, SimTime now) => member.Actor.Auras.HasAura(Buff, now) ? Constants.HotScaler : 1.0;
        sylvie.FluttercallHeal.HealMultipliers.Add(Grace);
        sylvie.RestoreLife.HotMultipliers.Add(Grace);
    }
}
