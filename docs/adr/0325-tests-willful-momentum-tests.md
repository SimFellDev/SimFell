# 0325. SigilWillfulMomentum empties Spirit Points and forces Spirit Refunds

Status: Accepted

## Context

Willful Momentum (sigil 39) tooltip: Spirit Rating rises by 7 / 11 / 17 / 23, and each Spirit Refund raises Main Stat by 1.5% / 2.6% /
3.7% / 4.8% for 4 seconds (ranks 1 to 4). A rating point is 0.16%. A second Spirit Refund during Willful Momentum restarts its 4 seconds,
and the bonus stays at one stack. A Spirit Refund's Spirit Points time the refund. The Spirit Refund of a cast gives Willful Momentum and
Rising Spirit to that same cast, so its hit deals more by both buffs. Detonate (Ardeos) hits a burning enemy alone.

## Decision

- Spirit Refunds are forced in every test (`Hero.SpiritRefundProc`).
- `SigilWillfulMomentum.Fight` and each test set `Hero.SpiritPoints` to 0, so the refund's Spirit Points have room to be gained.
- `SigilWillfulMomentum.Willful_Momentum_Raises_The_Hit_Of_The_Cast_That_Gave_The_Spirit_Refund` compares the cast with the sigil and a
  failed Spirit Refund against the same cast with a forced one. A Detonate row casts Searing Blaze first.
- Its Gunde row (Rupture) is skipped. Per the user, the rule is to be checked in the game, because the engine rolls a Rend cast's Spirit
  Refund after its first hit.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Sigils/SigilWillfulMomentum.cs`: `SigilWillfulMomentum.Fight`, `SigilWillfulMomentum.Willful_Momentum_Raises_The_Hit_Of_The_Cast_That_Gave_The_Spirit_Refund`
