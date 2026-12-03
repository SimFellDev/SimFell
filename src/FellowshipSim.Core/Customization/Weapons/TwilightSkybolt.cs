using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Core.Customization.Weapons;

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
