using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Core.Customization.Weapons;

public partial class FatefulArms : Weapon
{
    public const string WeaponName = "Fateful Arms";

    public override int WeaponAbilityId => WeaponPowerAbilityId;
    public override string Name => WeaponName;

    public override void Equip(Hero hero)
    {
        Ability = new FatedStrike(hero);
        base.Equip(hero);
    }
}
