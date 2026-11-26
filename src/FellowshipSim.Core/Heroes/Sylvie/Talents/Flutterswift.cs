namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 23: "Your Fluttercall: Heal has 100% faster tick rate for the first 12 seconds each time it begins healing a player."
/// Game data (the flutterfly manager, ubergraph 437 to 770): a tick period scaler of 0.5 for 12 s, so 1.5 s / Haste, then
/// 3 s / Haste.
/// </summary>
public partial class Flutterswift : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    /// <summary>
    /// Effect 1425 "Flutterswift" on Sylvie for the 12 s of the last cast's fast ticks, for action lists
    /// (<c>buff.flutterswift.up</c>). UNVERIFIED: the logs show no event of it.
    /// </summary>
    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, 1425, Constants.PinkButterflySimpleTalentIncreasedTickSpeedDuration);

    public override void Bind(Hero hero)
    {
        var heal = ((Sylvie)hero).FluttercallHeal;
        heal.FastStart = ((double)Abilities.FluttercallHeal.Constants.HotTickPeriod / Constants.PinkButterflySimpleTalentIncreasedTickSpeedTickPeriodIncrease,
            Constants.PinkButterflySimpleTalentIncreasedTickSpeedDuration);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability == heal) hero.Auras.Apply(Buff, now);
        };
    }
}
