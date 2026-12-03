namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class HealingHalo : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var halo = ((Xavian)hero).ShiningHalo;
        halo.Pulsed += (ctx, dealt) =>
        {
            if (dealt <= 0) return;
            PartyMember? least = null;
            foreach (var member in ctx.Party)
            {
                if (member.Health.IsDead) continue;
                if (least == null || member.Health.Share < least.Health.Share) least = member;
            }
            if (least != null) halo.HealAmount(ctx, least, dealt * Constants.HealsAllyDamageToHealingScaler);
        };
    }
}
