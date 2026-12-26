namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class Synchronicity : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var threshold = Tuned.Threshold * hero.Resources.Get(Aeona.Chrona).Max;
        aeona.AbilityDamageMultipliers.Add((ability, _) =>
            ability is Abilities.AeonaAbility { IsChronaSpender: false } && aeona.ChronaHeld > threshold ? Tuned.DamageMultiplier : 1.0);
        aeona.ChronaGainMultipliers.Add(_ => aeona.ChronaHeld < threshold ? Tuned.ResourceMultiplier : 1.0);
    }
}
