using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 651: "Your Rune of Renewal healing is four times as effective when triggered by your Radiant Blast." Tuning
/// <c>IncreasedEcho.HealMultiplier</c> 4.
/// </summary>
public partial class ShiningBlast : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Vigour)hero).RuneOfRenewal.EchoMultipliers.Add(ability => ability is RadiantBlast ? Constants.IncreasedEchoHealMultiplier : 1.0);
}
