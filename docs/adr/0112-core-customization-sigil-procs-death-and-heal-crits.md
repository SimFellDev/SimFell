# 0112. Sigil buffs stay through death, and a heal's crit counts as a hit's

Status: Accepted

## Context

- A sigil is the augmentation of an item's heroic slot (`ItemTrait.TraitCategory.Heroic`).
- Hidden Power is sigil 1. Tooltip: "Your abilities have a chance to grant you a stack of Hidden Power for a time. At the
  maximum stacks, Hidden Power is consumed and Power Revealed is granted to you for a time, increasing your Main Stat by
  an amount per rank. You can not gain Hidden Power stacks while Power Revealed is active on you." Effects: 2164 Hidden
  Power, 2165 Power Revealed. Combat logs show 6 deaths with Hidden Power stacks and 4 with Power Revealed, and no death
  removed them (Fc8v6yWxD14GQMnV fight 19 @ 473.014).
- Inspired Allegiance's buff: combat logs show 4 deaths, and no death removed it.
- Seized Opportunity is sigil 4. Tooltip: "Every set number of Critical Strikes you gain Critical Strike rating for a
  time. You can not gain stacks while Seized Opportunity is active on you." Counter effect 2111, buff effect 2110. Combat
  logs show 18 deaths, and no death removed the counter or the buff.
- Seized Opportunity's game data: `GA_Trait_Passive_CritsToIncreasedCritRating` (ability 1461) waits on
  `Event.Damage.CriticalHit` and `Event.Healing.CriticalHit` with their child tags (ubergraph 928). The sender
  (`CRCharacterBase` +0xB20, 0x1452E4900) gives the healer one event for each crit execution of a direct or periodic heal
  on any target, all-overheal ones included, and none for an absorb's application. The 12 s with no stacks is the
  listener's `Trait.CritsToIncreasedCritRating.CooldownDuration` (unhasted `WaitDelayCR`), equal to the buff's 12 s. In
  the 14 Sylvie slices of patch 0.5.1.0 with the sigil, damage crits plus heal crits while the buff is down equal the
  counter's stacks: 3tM2NRFDCnhkqdx6 fight 7, 344 + 492 = 836; Cv2g1xmVtpGnjzL3 fight 13, 379 + 571 = 950;
  mThk4v1f8WGbBd7Q fight 1, 780 + 1,204 = 1,984.
- Vengeful Soul is sigil 5. Tooltip: "Your critical strikes have a chance to increase your Main Stat for a time. If you
  are below a health threshold when Vengeful Soul triggers, you are also healed ..." Effect 2163. The heal has no effect on
  damage.
- Vengeful Soul's game data: `GA_Trait_Passive_CritsToIncreasedPrimaryStatBuff` waits on `Event.Damage.CriticalHit` and
  `Event.Healing.CriticalHit` with their child tags (ubergraph 987), and rolls `RollProcPerMinute` with the one tag
  `RandomStream.Traits.CritsToIncreasedPrimaryStatBuff` for both (122). In the 26 Sylvie slices of patch 0.5.1.0, of the
  799 gains of 1002163, 294 share their millisecond with a Prickly Vine crit, 361 with a Fluttercall: Heal crit and 182
  with a Life Petal crit.
- Willful Momentum is sigil 39. Tooltip: "Your Spirit Rating is increased. Whenever you trigger a Spirit Refund your Main
  Stat is increased for a time." Effect 2078.

## Decision

- `Sigil` derives from `Augmentation`.
- `HiddenPower.Stack` (effect 2164) and the Power Revealed aura (effect 2165) have `KeepsOnDeath`.
- `InspiredAllegiance.Buff` has `KeepsOnDeath`.
- `SeizedOpportunity.Counter` (effect 2111) and its buff (effect 2110) have `KeepsOnDeath`.
- `SeizedOpportunity.Bind` counts a crit from `Hero.OnHealingDone` as it counts one from `Hero.OnDamageDealt`, on the one
  counter.
- `VengefulSoul.Bind` rolls a crit from `Hero.OnHealingDone` as it rolls one from `Hero.OnDamageDealt`, on the one
  `RealPpm`.
- `WillfulMomentum.Bind` adds the rank's Spirit rating and applies `WillfulMomentum.Buff` (effect 2078) on each
  `Hero.OnSpiritRefund`.

## Code

- `src/FellowshipSim.Core/Customization/Sigils/Sigil.cs`: `Sigil`
- `src/FellowshipSim.Core/Customization/Sigils/HiddenPower.cs`: `HiddenPower.Stack`, `HiddenPower.Bind`
- `src/FellowshipSim.Core/Customization/Sigils/InspiredAllegiance.cs`: `InspiredAllegiance.Buff`
- `src/FellowshipSim.Core/Customization/Sigils/SeizedOpportunity.cs`: `SeizedOpportunity.Counter`,
  `SeizedOpportunity.Bind`
- `src/FellowshipSim.Core/Customization/Sigils/VengefulSoul.cs`: `VengefulSoul.Buff`, `VengefulSoul.Bind`
- `src/FellowshipSim.Core/Customization/Sigils/WillfulMomentum.cs`: `WillfulMomentum.Buff`, `WillfulMomentum.Bind`
