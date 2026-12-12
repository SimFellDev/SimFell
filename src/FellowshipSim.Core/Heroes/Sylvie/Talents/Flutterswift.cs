namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class Flutterswift : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public static readonly AuraDef Buff = AuraDef.Internal(TalentName, Constants.PinkButterflySimpleTalentIncreasedTickSpeedDuration);

    public override void Bind(Hero hero)
    {
        var heal = ((Sylvie)hero).FluttercallHeal;
        heal.FastStart = new((double)Abilities.FluttercallHeal.Constants.HotTickPeriod / Constants.PinkButterflySimpleTalentIncreasedTickSpeedTickPeriodIncrease,
            Constants.PinkButterflySimpleTalentIncreasedTickSpeedDuration);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability == heal) hero.Auras.Apply(Buff, now);
        };
    }
}
