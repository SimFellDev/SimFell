namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class SavingGrace : Talent
{
    public const int BuffEffectId = 3133;
    public const int ExhaustedEffectId = 3134;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId, t.Of<Tuning>().TalentDuration));
    public static readonly AuraDef Exhausted = AuraDef.Tuned(t => AuraDef.Effect("Saving Grace: Exhausted", ExhaustedEffectId,
        t.Of<Tuning>().TalentButterflyHealLowHealthBuffCooldown));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        sylvie.FlutterflyHealed += (ctx, member, _) =>
        {
            var now = ctx.CurrentTime;
            if (member.Health.Share > Tuned.HealthPercentToTrigger || member.Actor.Auras.HasAura(Exhausted, now)) return;
            member.Actor.Auras.Apply(Buff, now);
            member.Actor.Auras.Apply(Exhausted, now);
        };
        double Grace(PartyMember member, SimTime now) => member.Actor.Auras.HasAura(Buff, now) ? Tuned.HotScaler : 1.0;
        sylvie.FluttercallHeal.HealMultipliers.Add(Grace);
        sylvie.RestoreLife.HotMultipliers.Add(Grace);
    }
}
