# 0368. PricklyVine times each vine's throws, wither and destroy from BP_Mosse_ProjectileTurret

Status: Accepted

## Context

- Prickly Vine is ability 1057: a vine lasts 27 s and throws every 3 s for (75.9% of Intellect) magic damage. It has 2
  charges of 9 s and costs 18 Mana. Each vine raises all Flutterfly Healing by 3% and spawns 1 Boomshroom when it withers.
  Each throw is effect 1440 (`HeroMagicalDirect`, duration 27), logged as 1001440.
- The 3 s between throws is the ability text's `PricklyVinePeriod` placeholder.
- Game data `BP_Mosse_ProjectileTurret` sets `DespawnTimer` at `Lifetime` + `SpawnDuration` + `RandomSpawnDelay` +
  `AnimationProjectileFireDelay` + 1 (ubergraph 7017 to 7253). The first `FireProjectileTimer` launch is at
  `RandomSpawnDelay` + `SpawnDuration` + `AnimationProjectileFireDelay` (6927). `TimeToDeactivate` pauses the timers (7339
  to 7465). The wither is therefore 28 s after the first throw, with throws at 0 to 27 s, 10 of them. Combat logs
  xkGbdm8aNDwTcgjF fight 17: the vine cast at 15.704 hits 65.1 from 17.309 to 44.222, 10 throws.
- `StartDespawn`'s `Delay(2)` precedes `K2_DestroyActor` (ubergraph 4490). The wither raises the Despawned event (4435,
  Nurtured Haven). The destroy's EndPlay leaves the Boomshroom (4876) and removes the vine from `SpawnedTurrets` (4647).
  The count of `SpawnedTurrets` is the Flutterfly Healing bonus (`GMMC_Mosse_PinkButterfly_IncreasedHealPerVine` 174 to
  630).
- Game data (game-data-authority): the Haste attribute is each throw's damage factor, taken at the spawn as
  `SetByCaller.DamageScale` (spawner ubergraph 103 to 330). The 3 s `FiringPeriod` has no haste (turret 6619, 6927).
- Enfeebling Rootsap is ability 1047: 45 s, 77 Mana. Its debuff is effect 2232 (DamageScale MultiplyCompound 0.8, 10 s).
  The commanded vine casts it for `TurretChannelDuration` 10 s with no throw and withers at the end of the cast. Combat
  logs: debuff 1002232 lasts 10.03 s (xkGbdm8aNDwTcgjF fight 17, applied at 64.540, removed at 74.565).
- `AC_Mosse_ProjectileTurretHandler` commands the uncommanded vine with the least `DespawnTimer` left (ubergraph 84 to
  939, 2625). Its fire timers return while `CustomChannelTargetActive` is set (`BP_Mosse_ProjectileTurret` ubergraph 7540,
  7570). It begins to wither as effect 2232 leaves the enemy (7689 to 7735). Its own lifetime's end waits for that (5329
  to 5359), so it withers past its own end too.
- Hero 14's spiritAbility text: "Each time you trigger the Spirit Refund you ... spawn a Prickly Vine next to you".
- Symbiosis is talent 661. Its throw factor is 1 + 0.12 x the Pink Flutterflies healing through Fluttercall: Heal: the
  GMMC's `CalculateBaseMagnitude` (217 to 534) reads `Get Amount of Butterflies`, the pink ones in the Activated state.
  Restore Life's Pollinating effect has them Occupied and Sylvie's Idle effect has them Available. Its extra Life Petal
  tick is x0.25 at the petal's wane now (ubergraph 3363).

## Decision

- `PricklyVine.Spawn` is every vine's start: a cast, Fluttercall: Jubilee, Unrelenting Thicket, and each Spirit Refund
  (`Sylvie.Initialize` adds `PricklyVine.Spawn` to `OnSpiritRefund`).
- `PricklyVine.ThrowPeriod` is 3 s. `PricklyVine.ThrowingSeconds` is `VineSeconds` + 1, 28 s from the first throw to the
  wither.
- `PricklyVine.WitherSeconds` is 2 s from the wither to the destroy. `PricklyVine.Wither` raises `Withered` at the wither
  and buds the Boomshroom at the destroy. `SylvieGarden.Vines` counts a vine until its destroy (`PricklyVineSpawn.Ends`),
  so the Flutterfly Healing bonus lasts through the wither.
- `PricklyVine.Spawn` takes 1 + Haste once at the spawn as each throw's damage factor. The throw period has no haste.
- `PricklyVine.Command` takes `SylvieGarden.FirstUncommandedVine`: the uncommanded vine withering first. It cancels the
  vine's throws, and the vine withers at the end of Enfeebling Rootsap's `TurretChannelDuration`, past its own end too.
- `Symbiosis.Bind` adds 1 + 0.12 x `FluttercallHeal.AssignedCount` to `PricklyVine.ThrowMultipliers`, and a
  `LifePetal.ExtraTick` at `Symbiosis.ExtraTickPower` (0.25) to `PricklyVine.Thrown`.

## Code

- `src/FellowshipSim.Core/Heroes/Sylvie/Abilities/PricklyVine.cs`: `PricklyVine`, `PricklyVine.Spawn`,
  `PricklyVine.ThrowPeriod`, `PricklyVine.ThrowingSeconds`, `PricklyVine.WitherSeconds`, `PricklyVine.Command`,
  `PricklyVine.Wither`
- `src/FellowshipSim.Core/Heroes/Sylvie/Abilities/EnfeeblingRootsap.cs`: `EnfeeblingRootsap`, `EnfeeblingRootsap.Execute`
- `src/FellowshipSim.Core/Heroes/Sylvie/SylvieGarden.cs`: `SylvieGarden.Vines`, `SylvieGarden.FirstUncommandedVine`
- `src/FellowshipSim.Core/Heroes/Sylvie/Sylvie.cs`: `Sylvie.Initialize`
- `src/FellowshipSim.Core/Heroes/Sylvie/Talents/Symbiosis.cs`: `Symbiosis.Bind`
