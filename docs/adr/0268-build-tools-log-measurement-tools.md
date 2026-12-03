# 0268. The measure tools take a tank's health loss from the log's damage and absorb events

Status: Accepted

## Context

The logged `amount` of a hit includes the shield-absorbed part (WP20: damage driver 0x1450DCF40, health falls by
max(round(T x DamageMitigationScale) - A, 0) at 0x1450DD3E9). The log's health falls by the amount at the damage event and
rises by min(absorbed, amount) at the next event with no heal event, so a hit takes max(amount - absorbed, 0) of health.
A miss, dodge or parry has no `unmitigatedAmount` in the log. A release and respawn has no resurrect event. In a
whole-fight or slice file the `dungeonstart` event is first among the events.

## Decision

- `tools/measure-external-healing-interval.cs` measures `ExternalHealing.DefaultInterval` as the median seconds from a
  hit on the tank with health loss above 0 to the next heal on it from another player with amount above 0.
  - A hit is a damage event on the tank from a source that is no player of the fight. Its health loss is
    max(amount - absorbed, 0).
  - A hit with no heal after it is left out. `--by-amount` uses amount above 0 in place of health loss.
  - With no slice named, it takes the first `--per-hero` (file name order) tank slices
    (`<report>_fight<N>_p<player>.raw.json`) of `GamePatch.Current` whose player is of that hero.
  - `Head` reads the dungeon level from the `dungeonstart` event and stops.
- `tools/measure-tank-shares.cs` measures `TankMemberShares` and `PartyRevival.Seconds` over whole-fight files.
  - A tank's share of a damage class is (amount + other players' absorbs - own heals - absorb restores) /
    unmitigatedAmount over enemy hits on the tank player. Amount is after every absorb. Other players' absorbs are the
    absorbed events on the tank by the hit's ability (`extraAbilityGameID`). Own heals are the tank's heal events on
    itself. Absorb restores are min(absorbed, amount) of each hit.
  - A miss, dodge or parry counts the mean `unmitigatedAmount` of its ability's landed hits on the tank in the file,
    added at the file's end, since the sim's tank member avoids no hit.
  - Own heals and restores divide over the classes by each class's part of amount + other absorbs. A share under 0 is 0.
  - A hit's class (`DamageTakenShares.ClassOf`) comes from its ability. Each creature ability's hits are keyed by log ID:
    the slot's `AbilityId`, and each hit's `EffectId` + 1,000,000. School and preset flags come from the generated
    creatures. An ability of no creature follows `IncomingHitTerms`: type 1024 is Magic, an ability with a miss, dodge or
    parry on any player of the file is an auto attack (`DamageTakenClass.PhysicalAutoAttack`, the combat log's rule for
    an auto attack), and any other is Physical.
  - `PartyRevival` is, in a file where every member is dead at one time, the seconds from the last death to the first
    resurrect event after it. A dead member is alive again at a resurrect event on it or at its first event as source
    with health above 0.

## Code

- `tools/measure-external-healing-interval.cs`: `Gaps`, `Head`, `Median`
- `tools/measure-tank-shares.cs`: `ClassOf`, `Tally`
