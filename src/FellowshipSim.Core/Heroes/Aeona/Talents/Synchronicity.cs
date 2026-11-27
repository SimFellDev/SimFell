namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 537: "When you are above 50% Chrona you deal 15% more damage with your abilities that do not spend Chrona. When you
/// are below 50% Chrona you generate 25% more Chrona." Rows of ability 1872: <c>Constants.Threshold</c>,
/// <c>Constants.DamageMultiplier</c> (effect 2596, DamageScale x1.15) and <c>Constants.ResourceMultiplier</c> (1.15, where the
/// text has 25%; UNVERIFIED which). WcTBrQNX46m9axqP fights 7 and 12 have the talent.
/// </summary>
public partial class Synchronicity : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        double threshold = Constants.Threshold * Aeona.Chrona.Max;
        aeona.AbilityDamageMultipliers.Add((ability, _) =>
            ability is Abilities.AeonaAbility { IsChronaSpender: false } && aeona.ChronaHeld > threshold ? Constants.DamageMultiplier : 1.0);
        aeona.ChronaGainMultipliers.Add(_ => aeona.ChronaHeld < threshold ? Constants.ResourceMultiplier : 1.0);
    }
}
