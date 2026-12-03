namespace FellowshipSim.Core.Customization.Weapons;

public partial class SahrilsWrath : Weapon
{
    public const string WeaponName = "Sahril's Wrath";

    public override int WeaponAbilityId => WeaponPowerAbilityId;
    public override string Name => WeaponName;

    public override void Equip(Hero hero)
    {
        Ability = new WeaponAbilities.SahrilsWrath(hero);
        base.Equip(hero);
    }
}
