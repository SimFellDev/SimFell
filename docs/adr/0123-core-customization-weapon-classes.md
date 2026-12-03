# 0123. A weapon is identified by its weapon ability, one class per weapon power

Status: Accepted

## Context

- Combat logs list the weapon ability in the weapon tree.
- Game items grant the weapon powers, and one item ID names a different item for each hero:
  - Weapon power 348, weapon ability Al'zerac's Shackle: item 5987, Darkfrost Arms (Helena), Darkfrost Talons (Meiko)
    and Darkfrost Drakecarver (Xavian).
  - Weapon power 349, weapon ability Voidbringer's Touch: item 5980, Void-touched Conduit (Rime), the Void-touched
    weapons of Ardeos, Elarion, Mara and Tariq, and Voidbringer's Renders (Gunde).
  - Weapon power 350, weapon ability Twilight Skybolt: the healers' weapons, Aeona's Elheryn's Guiding Sandglass and the
    Sylvie and Vigour items.
  - Weapon power 351, weapon ability Sahril's Wrath: item 5982, Forgefather's Axes (Gunde), Sahril's Vengeance (Mara)
    and Sahril's Reckoning (Tariq).
  - Weapon power 352, weapon ability Sahril's Aegis: item 5981, Sahril's Arms (Helena), Sahril's Grasp (Meiko) and
    Sahril's Greatsword (Xavian).
  - Weapon power 354, weapon ability Fated Strike: item 5985, Fateful Arms (Helena), Fists of Fate (Meiko) and Fateful
    Dawnrender (Xavian); item 5984, Fateful Cleavers (Gunde), Fateful Blades (Mara) and Fateful Basher (Tariq).
  - Weapon power 357, weapon ability Icicles of An'zhyr: item 5986, Frozen Staff of An'zhyr (Ardeos), Frozen Longbow of
    An'zhyr (Elarion) and Rime's weapon under the name Void-touched Conduit.
  - Weapon power 358, weapon ability Zeraleth's Hunger: item 5983, Zeraleth's Arms (Helena), Zeraleth's Claws (Meiko)
    and Zaraleth's Mournfang (Xavian); item 5984, The Devourer's Hour (Aeona), Zeraleth's Scythe (Sylvie) and Zeraleth's
    Compendium (Vigour).

## Decision

- `Weapon.WeaponAbilityId` is the weapon's key. `Weapon.Equip` gives the hero its weapon ability.
- Each weapon class is named after its weapon power or an item granting it: `DarkfrostArms`, `VoidTouchedConduit`,
  `TwilightSkybolt`, `SahrilsWrath`, `SahrilsAegis`, `FatefulArms`, `FrozenStaffOfAnzhyr`, `ZeralethsArms`.
- `VoidTouchedConduit.WeaponAbilityId` is `VoidbringersTouch.AbilityId`, because Rime's item 5986 also has the name
  Void-touched Conduit and grants weapon power 357. Every other weapon class takes the generated
  `WeaponPowerAbilityId`.

## Code

- `src/FellowshipSim.Core/Customization/Weapons/Weapon.cs`: `Weapon.WeaponAbilityId`, `Weapon.Equip`
- `src/FellowshipSim.Core/Customization/Weapons/VoidTouchedConduit.cs`: `VoidTouchedConduit.WeaponAbilityId`
- `src/FellowshipSim.Core/Customization/Weapons/DarkfrostArms.cs`: `DarkfrostArms`
- `src/FellowshipSim.Core/Customization/Weapons/FatefulArms.cs`: `FatefulArms`
- `src/FellowshipSim.Core/Customization/Weapons/FrozenStaffOfAnzhyr.cs`: `FrozenStaffOfAnzhyr`
- `src/FellowshipSim.Core/Customization/Weapons/SahrilsAegis.cs`: `SahrilsAegis`
- `src/FellowshipSim.Core/Customization/Weapons/SahrilsWrath.cs`: `SahrilsWrath`
- `src/FellowshipSim.Core/Customization/Weapons/TwilightSkybolt.cs`: `TwilightSkybolt`
- `src/FellowshipSim.Core/Customization/Weapons/ZeralethsArms.cs`: `ZeralethsArms`
