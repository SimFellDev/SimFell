using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Core.Customization.Weapons;

public partial class ZeralethsArms : Weapon
{
    public const string WeaponName = "Zeraleth's Arms";

    public override int WeaponAbilityId => WeaponPowerAbilityId;
    public override string Name => WeaponName;

    public override void Equip(Hero hero)
    {
        Ability = new ZeralethsHunger(hero);
        base.Equip(hero);
    }
}
