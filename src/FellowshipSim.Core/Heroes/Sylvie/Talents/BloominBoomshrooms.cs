namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 32: "Your Shroomsplosion ability can now target allies, sending up to 5 Boomshrooms to detonate on them, instantly
/// healing them for 231% Intellect each. When targeting allies in this way, the Boomshroom still deals its normal damage to
/// nearby enemies." The heal is effect 2241 (<c>HeroMagicalDirect</c>), on the living member with the least health share for
/// each of a cast's first 5 Boomshrooms. No Sylvie of the logs has it. UNVERIFIED: the allies a cast picks.
/// </summary>
public partial class BloominBoomshrooms : Talent
{
    public const int HealEffectId = 2241;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        var shroom = sylvie.Shroomsplosion;
        int sent = 0;
        SimTime cast = SimTime.FromSeconds(-1);
        shroom.Exploded += (ctx, _) =>
        {
            if (ctx.CurrentTime - cast > SimTime.FromSeconds(1)) { cast = ctx.CurrentTime; sent = 0; }
            if (sent++ >= Constants.AllyTargetHealMaxNumOfMinionsToAlly) return;
            if (PartyTargets.LeastHealth(ctx) is { } member)
                shroom.Heal(ctx, member, Constants.AllyTargetHealHealIntellectCoefficient, logId: LogIds.Effect(HealEffectId));
        };
    }
}
