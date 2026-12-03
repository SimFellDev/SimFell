# 0285. Generic tests check critical strikes and Spirit on every hero

Status: Accepted

## Context

- Below 100% crit chance, a critical strike deals 2 x (1 + crit power) times the base damage. Above 100% crit chance every strike is a
  grievous critical strike, dealing 2 x (1 + crit power) plus the crit chance over 100%, times the base damage. At 150% crit chance with
  Biting Cold: 2.2 + 0.5 = 2.7.
- Crit power comes from the Biting Cold talent (10%) or Blessing of the Deathdealer - II (6%, the Amethyst gem's rank 10 node). The
  Amethyst gem's power of 1500 unlocks every node up to rank 10, and its other nodes add crit chance.
- Rising Spirit is the buff every Spirit Refund gives: +5% main stat per stack, up to 10 stacks, for 10 seconds, on every hero.
- Every hero regains 1 Spirit Point every 3 seconds in combat. The Spirit stat raises the chance of a Spirit Refund and leaves this
  regeneration unchanged.
- A Spirit Refund comes when the hero spends its resource (Gunde: when a cast applies Rend). It gives the resource back a moment later, a
  Rising Spirit stack and Spirit Points. Elarion's Focus regenerates.
- Casting an ultimate gives Spirit of Heroism for 20 seconds: 30% haste, added to the hero's own haste.

## Decision

- `CriticalStrike` tests use Rime's Frost Bolt with every hit forced to crit or not. Crit power comes from Biting Cold or from Blessing of
  the Deathdealer - II at 1500 Amethyst gem power, and both follow one formula. The test reads the crit chance from the fight.
- `SpiritRefund` covers what every hero's refund gives. Hero-specific refund effects (Rime's orbs, Mara's Energy) are in the hero's own
  tests. The spent-resource refund test leaves out Gunde, whose refund comes from applying Rend, and Elarion has a test of his own.
- `RisingSpirit`, `SpiritPoints` and `Ultimate` run over every hero.

## Code

- `tests/FellowshipSim.Tests/Functional/Generic/CriticalStrike.cs`: `CriticalStrike`
- `tests/FellowshipSim.Tests/Functional/Generic/RisingSpirit.cs`: `RisingSpirit`
- `tests/FellowshipSim.Tests/Functional/Generic/SpiritPoints.cs`: `SpiritPoints`
- `tests/FellowshipSim.Tests/Functional/Generic/SpiritRefund.cs`: `SpiritRefund`
- `tests/FellowshipSim.Tests/Functional/Generic/Ultimate.cs`: `Ultimate`
