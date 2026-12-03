using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Core.Customization.Weapons;

public partial class FrozenStaffOfAnzhyr : Weapon
{
    public const string WeaponName = "Frozen Staff of An'zhyr";

    public override int WeaponAbilityId => WeaponPowerAbilityId;
    public override string Name => WeaponName;

    public override void Equip(Hero hero)
    {
        Ability = new IciclesOfAnzhyr(hero);
        base.Equip(hero);
    }
}
