namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 448: "When your Circle of Light heals a player, they are healed for an additional 50% of the initial heal over 12
/// seconds, accumulatively." Tuning <c>HealToHotScaler</c> 0.5, <c>HotDuration</c> 12 and <c>HotPeriod</c> 1.5: each heal adds
/// half its <c>amount + overheal</c> to the member's heal over time, spread over its ticks. UNVERIFIED: no Vigour slice of the
/// patch has the talent.
/// </summary>
public partial class EnduringLight : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var circle = ((Vigour)hero).CircleOfLight;
        circle.Healed += (ctx, done, member) =>
        {
            double total = (done.Amount + done.Overheal) * Constants.HealToHotScaler;
            int ticks = (int)Math.Round(Constants.HotDuration / Constants.HotPeriod);
            for (int i = 1; i <= ticks; i++)
            {
                ctx.Schedule(SimTime.FromSeconds(i * Constants.HotPeriod), c => circle.HealAmount(c, member, total / ticks, periodic: true), TalentName);
            }
        };
    }
}
