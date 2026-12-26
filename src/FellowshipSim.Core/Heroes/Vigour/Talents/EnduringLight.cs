namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class EnduringLight : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var circle = ((Vigour)hero).CircleOfLight;
        circle.Healed += (ctx, done, member) =>
        {
            var total = (done.Amount + done.Overheal) * Tuned.HealToHotScaler;
            var ticks = (int)Math.Floor((Tuned.HotDuration + Tolerance.Rounding) / Tuned.HotPeriod);
            for (var i = 1; i <= ticks; i++)
            {
                ctx.Schedule(SimTime.FromSeconds(i * Tuned.HotPeriod), c => circle.HealAmount(c, member, total / ticks, periodic: true), TalentName);
            }
        };
    }
}
