namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class Flutterswift : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Internal(TalentName,
        t.Of<Tuning>().PinkButterflySimpleTalentIncreasedTickSpeedDuration));

    public override void Bind(Hero hero)
    {
        var heal = ((Sylvie)hero).FluttercallHeal;
        heal.FastStart = new(heal.Tuned.HotTickPeriod / Tuned.PinkButterflySimpleTalentIncreasedTickSpeedTickPeriodIncrease,
            Tuned.PinkButterflySimpleTalentIncreasedTickSpeedDuration);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability == heal) hero.Auras.Apply(Buff, now);
        };
    }
}
