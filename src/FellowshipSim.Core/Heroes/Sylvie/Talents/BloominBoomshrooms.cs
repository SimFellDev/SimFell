namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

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
