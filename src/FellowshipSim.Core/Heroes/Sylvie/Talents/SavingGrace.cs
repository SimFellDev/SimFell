namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 664: "When your Fluttercall: Heal or Fluttercall: Restore Life heals an ally at 50% health or below they gain Saving
/// Grace for 8 seconds. The healing over time portion of your Fluttercall: Restore Life and Fluttercall: Heal is 100% more
/// powerful on allies with Saving Grace. Saving Grace can not be applied more than once every 30 seconds." Effects 3133 and
/// 3134 (Saving Grace: Exhausted, 30 s) on the ally. No Sylvie of the logs has it.
/// </summary>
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
