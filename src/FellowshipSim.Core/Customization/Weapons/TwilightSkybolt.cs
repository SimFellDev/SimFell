using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Core.Customization.Weapons;

/// <summary>
/// The healers' weapon of weapon power 350, Twilight Skybolt (Aeona's Elheryn's Guiding Sandglass and the Sylvie and Vigour
/// items of that power): its weapon ability is Twilight Skybolt.
/// </summary>
public partial class TwilightSkybolt : Weapon
{
    public override int WeaponAbilityId => WeaponPowerAbilityId;
    public override string Name => WeaponPowerName;

    public override void Equip(Hero hero)
    {
        Ability = new WeaponAbilities.TwilightSkybolt(hero);
        base.Equip(hero);
    }
}
