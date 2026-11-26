namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 20: "Hold down Fluttercall: Heal for 2 seconds to Overcharge it, causing the ability to be cast on up to 4 allies
/// within 4000 range in one cast. The mana cost is increased by 100% when Overcharged." Every cast is overcharged (combat logs:
/// each cast of the talented players applies 1001445 to 4 players, xkGbdm8aNDwTcgjF fight 17 and p8VJDcBdxa7ghqG3 fight
/// 124), on the 4 allies nearest the target (<c>ClosestActorSet</c>, ubergraph 2083): every living member of a party of 4.
/// </summary>
public partial class SynchronizedFluttering : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var heal = ((Sylvie)hero).FluttercallHeal;
        heal.Overcharged = true;
        heal.SynchronizedFlutteringManaMultiplier = Constants.CastedMultiManaMultiplier;
    }
}
