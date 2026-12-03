# 0378. Vigour's rune abilities share their Grand Design in RuneAbility

Status: Accepted

## Context

Soulbrand (ability 994), Rune of Renewal (ability 995) and Luminous Barrier (ability 996) each spend a Radiant Rune, and
Runic Proliferation raises each by its `RuneAbilityEnhancement`. Their tooltip text: "GRAND DESIGN: Hold down the ability
button until a cast bar is displayed to cast this ability on up to 4 targets at 60% power. Requires 2 Radiant Runes."
Ability 995's tooltip has "up to 4 targets" and "Instantly heal target ally". Abilities 994, 995 and 996 have the same
tuning `ChargeUpMultiple.Cost` (the runes of a Grand Design) and `ChargeUpMultiple.DamageMultiplier` (its power). The
record's cast time is 1.2 s, hasted.

With Grand Proliferation, a cast under Runic Proliferation is a Grand Design at 120% power whenever the hero has 2 runes: the
Runic Proliferation 1.2 multiplier, in place of the 0.6 of a held Grand Design. game-data-authority:
`GA_Vigor_SingleTargetChargedHot` L2632 to 2705 commits the cast under Runic Proliferation at once.

Combat logs, the casts of the 26 Vigour slices:

- Outside Runic Proliferation each instant cast has one target: 519 Soulbrands, 929 Runes of Renewal, 311 Luminous
  Barriers.
- The casts after a begincast mostly have 4 targets: 768 of 815 Soulbrands, 566 of 596 Runes of Renewal and 587 of 958
  Luminous Barriers.
- Under Runic Proliferation every cast is instant.

Combat logs of the power:

- 1cAfr4DvZKzMqV76 fight 10 @ 25.355: Rune of Renewal on 4 members under Runic Proliferation heals 12,609, and a cast on one
  member before it 11,330, the ratio of 1.2 within the spread. At 1.472, a cast on 4 members without it heals 3,005, 0.6 of
  a cast on one within the spread.
- Fc8v6yWxD14GQMnV fight 19: Luminous Barrier absorbs 6,759 a target on a tap, 4,103 a target on a held cast of 3 targets,
  3,994 on a held cast of 1, and 8,219 under Runic Proliferation.

Combat logs of the runes (D1fBhVPkwYKXWbpr fight 1, Fc8v6yWxD14GQMnV fight 19): the runes drop by 2 at each held Luminous
Barrier and Soulbrand of 1 to 4 targets, and at each Grand Proliferation cast on 1 target.

## Decision

- `RuneAbility` is the base class of `Soulbrand`, `RuneOfRenewal` and `LuminousBarrier`.
- `RuneAbility.GrandDesignTargets` is 4. `RuneAbility.GrandDesignRunes` and `RuneAbility.GrandDesignPower` are Rune of
  Renewal's `ChargeUpMultipleCost` and `ChargeUpMultipleDamageMultiplier`, the same tuning as abilities 994 and 996.
- `RuneAbility.GrandDesignNow` is true for a held press (`Ability.Held`) or a cast of `RuneAbility.GrandProliferation`
  under Runic Proliferation, with 2 runes held.
- `RuneAbility.GetAdjustedCastTime`: a tap is instant on one target, a held Grand Design has the record's hasted cast time,
  and Grand Proliferation's Grand Design is instant.
- `RuneAbility.Power`: ×`RunicProliferation.RuneAbilityEnhancement` under Runic Proliferation, else ×`GrandDesignPower` for a
  Grand Design on any number of targets, times `Vigour.TakeCastPower` and `RuneAbility.PowerMultipliers`.
- `RuneAbility.PayRunes` spends `GrandDesignRunes` for a Grand Design on any number of targets, else `SingleRunes`.

## Code

- `src/FellowshipSim.Core/Heroes/Vigour/Abilities/RuneAbility.cs`: `RuneAbility.GrandDesignTargets`,
  `RuneAbility.GrandDesignRunes`, `RuneAbility.GrandDesignPower`, `RuneAbility.GrandProliferation`,
  `RuneAbility.GrandDesignNow`, `RuneAbility.GetAdjustedCastTime`, `RuneAbility.Power`, `RuneAbility.PayRunes`
