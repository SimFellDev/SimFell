using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.Weapons;

public abstract class Weapon
{
    public Tunings Tunings { get => field ??= Tunings.Default; internal set => field = Tunings.SetOnce(field, value, this); }

    public abstract int WeaponAbilityId { get; }
    public abstract string Name { get; }

    public virtual string? Icon => null;

    public virtual Ability? Ability { get; protected set; }

    public virtual void Equip(Hero hero)
    {
        hero.EquippedWeapon = this;
        if (Ability != null)
        {
            hero.WeaponAbility = Ability;
            if (!hero.Abilities.Any(a => a.Name.Equals(Ability.Name, StringComparison.OrdinalIgnoreCase)))
            {
                hero.Abilities.Add(Ability);
            }
        }
    }
}
