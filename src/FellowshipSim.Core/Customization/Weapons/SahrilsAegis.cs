namespace FellowshipSim.Core.Customization.Weapons;

public partial class SahrilsAegis : Weapon
{
    public const string WeaponName = "Sahril's Aegis";

    public override int WeaponAbilityId => WeaponPowerAbilityId;
    public override string Name => WeaponName;

    public override void Equip(Hero hero)
    {
        Ability = new WeaponAbilities.SahrilsAegis(hero);
        base.Equip(hero);
    }
}
