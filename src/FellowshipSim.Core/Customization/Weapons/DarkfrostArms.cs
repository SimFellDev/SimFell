using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Core.Customization.Weapons;

public partial class DarkfrostArms : Weapon
{
    public const string WeaponName = "Darkfrost Arms";

    public override int WeaponAbilityId => WeaponPowerAbilityId;
    public override string Name => WeaponName;

    public override void Equip(Hero hero)
    {
        Ability = new AlzeracsShackle(hero);
        base.Equip(hero);
    }
}
