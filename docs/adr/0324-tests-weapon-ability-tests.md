# 0324. Weapon ability tests: one file per weapon ability, cooldowns in WeaponCooldowns

Status: Accepted

## Context

Rime, Ardeos and Elarion can have Chronoshift, Icicles of An'zhyr, Voidbringer's Touch and Nature's Fury. Gunde, Mara and Tariq can have
Fated Strike, Sahril's Wrath and Voidbringer's Touch.

- Fated Strike (Fateful Arms) tooltip: "Strike target enemy, dealing 739% damage to it and cleaving for 287.4% damage to nearby enemies.
  Fated Strike applies Glorious Purpose to you for 6 seconds, granting you +200% increased Cooldown Acceleration for the duration." Beyond
  3 nearby enemies each takes sqrt(3 / nearby enemies) of the cleave, and the target's hit stays whole. The count leaves the target out: in
  combat logs, each cleave hit on 26 other enemies is 2.874 / 7.39 x sqrt(3/26) of the target's hit.
- Icicles of An'zhyr (Frozen Staff of An'zhyr) tooltip: "Conjure 3 waves of icicles to pelt the target area, dealing 144% Main Stat frost
  damage to all enemies in the area with each wave. Enemies hit by the final wave are afflicted by Curse of An'zhyr permanently, taking
  38.4% Main Stat frost damage every 3 seconds. Enemies afflicted by Curse of An'zhyr take +200% increased direct damage from Icicles of
  An'zhyr. Can be cast during Global Cooldown."
- Nature's Fury (Branch of the Everliving) tooltip: "Conjure the forces of nature to bounce between up to 4 enemies, dealing 1397.7% Main
  Stat nature damage to each one. The 1st hit from Nature's Fury has +100% increased damage or healing. Nature's Fury has an additional
  +30% Critical Strike chance." The dice pick each bounce's enemy.
- Sahril's Wrath (Sahril's Arms) tooltip: "Instantly deal 2109% fire damage to all enemies within a 1000 radius. You gain 1 stack of
  Sundering Wrath for each enemy hit up to a maximum of 5 stacks, granting you +6% additional critical strike chance per stack for 20
  seconds. Can be cast during Global Cooldown." Beyond 1 enemy each takes sqrt(1 / enemies) of the damage. The threshold of 1 enemy comes
  from the game data.
- Voidbringer's Touch (Void-touched Conduit, every hero) tooltip: "Apply Voidbringer's Touch to target enemy for 15 seconds, causing 10% of
  all damage you deal to any enemy to be replicated and stored in the effect. Once Voidbringer's Touch expires, or a total of 4250% Main
  Stat damage has been accumulated, the effect erupts in a shadowy explosion, instantly dealing the accumulated damage to the target.
  Voidbringer's Touch has +100% critical strike chance. [...] always triggers if the damage it holds is greater than the remaining health
  of the enemy [...] Can be cast during Global Cooldown." It stores every hit dealt before the eruption, Gunde's Rend ticks included.
  Short of the 4250% cap, the eruption is the stored damage's share of a hit at the cap: a critical strike (x2) with its +100% crit chance,
  through the damage bonuses like any hit, the class balancing aura included (Rime and Mara 1.04, Ardeos 1.1, Elarion 1.08, Gunde and Tariq
  1.0). The touch usually erupts at the cap in play.
- Blessing of the Commander shortens the weapon ability's cooldown too, by 12% at 1500 Emerald gem power.

## Decision

- Each weapon ability's effects are in its own file (`WeaponChronoshift`, `WeaponFatedStrike`, `WeaponIciclesOfAnzhyr`, `WeaponNaturesFury`,
  `WeaponSahrilsWrath`, `WeaponVoidbringersTouch`). `WeaponCooldowns` has every weapon ability's cooldown and global-cooldown casting, over
  every hero that can have each weapon.
- `WeaponCooldowns.Blessing_Of_The_Commander_Shortens_A_Weapon_Abilitys_Cooldown` reads each weapon ability once, on one of its heroes. The
  amount at each gem power is the gem's own rule, in `GemEmerald`.
- `WeaponCooldowns.A_Weapon_Ability_Can_Be_Cast_During_The_Global_Cooldown` covers Icicles of An'zhyr, Voidbringer's Touch and Sahril's
  Wrath. Each hero's instant ability starts the global cooldown.
- `WeaponFatedStrike` checks the cleave against sqrt(3 / nearby enemies), with the target left out of the count. Glorious Purpose's effect
  on Fated Strike's own cooldown is in `WeaponCooldowns`.
- `WeaponNaturesFury` reads the bounces' hits without regard to which enemy each picks.
- `WeaponSahrilsWrath` checks each enemy's hit against sqrt(1 / enemies).
- `WeaponVoidbringersTouch` stores damage with a single-target ability of each hero, and checks an eruption short of the cap against the
  cap's crit hit times the balancing aura.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Weapons/WeaponCooldowns.cs`: `WeaponCooldowns.Blessing_Of_The_Commander_Shortens_A_Weapon_Abilitys_Cooldown`, `WeaponCooldowns.A_Weapon_Ability_Can_Be_Cast_During_The_Global_Cooldown`
- `tests/FellowshipSim.Tests/Functional/Gear/Weapons/WeaponFatedStrike.cs`: `WeaponFatedStrike`
- `tests/FellowshipSim.Tests/Functional/Gear/Weapons/WeaponIciclesOfAnzhyr.cs`: `WeaponIciclesOfAnzhyr`
- `tests/FellowshipSim.Tests/Functional/Gear/Weapons/WeaponNaturesFury.cs`: `WeaponNaturesFury`
- `tests/FellowshipSim.Tests/Functional/Gear/Weapons/WeaponSahrilsWrath.cs`: `WeaponSahrilsWrath`
- `tests/FellowshipSim.Tests/Functional/Gear/Weapons/WeaponVoidbringersTouch.cs`: `WeaponVoidbringersTouch`
