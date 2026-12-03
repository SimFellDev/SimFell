using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Core.Customization.Weapons;

public class VoidTouchedConduit : Weapon
{
    public const string WeaponName = "Void-touched Conduit";

    public override int WeaponAbilityId => VoidbringersTouch.AbilityId;
    public override string Name => WeaponName;

    public override void Equip(Hero hero)
    {
        Ability = new VoidbringersTouch(hero);
        base.Equip(hero);
    }
}
