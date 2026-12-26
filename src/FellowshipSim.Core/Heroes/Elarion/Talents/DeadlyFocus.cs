using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class DeadlyFocus : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<FocusedShot>() is { } focusedShot)
        {
            focusedShot.AddDamageMultiplier(Tuned.EnhancedDamageScaler);
            focusedShot.FocusGainMultiplier *= Tuned.EnhancedResourceGenerationScaler;
        }
        hero.GetAbility<CelestialShot>()?.AddDamageMultiplier(Tuned.EnhancedDamageScaler);
    }
}
