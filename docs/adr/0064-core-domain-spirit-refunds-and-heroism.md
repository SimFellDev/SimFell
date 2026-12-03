# 0064. Spirit Refund, Rising Spirit and Spirit of Heroism are shared mechanics of Hero

Status: Accepted

## Context

- The Spirit ability's cost is 100 (game data). A Spirit Refund grants 1.0 Spirit Point (game data), and
  2.0 Spirit Points for Rime (game data).
- Rising Spirit's duration limit is 20.0 s (game data). The game adds time per stack to the effect's total and stops at
  the limit, so a stack past it leaves the expiry. In the 23 Mara fights of data/fights no buff runs over the limit, and
  the buffs at the highest stack counts end at it: T2qLPpmMkrAtJ9B1 fight 18, applied 95.261, removed 115.267. The limit
  fits the removal of 191 of Rime's 193 chains of 2 or more stacks and 939 of Helena's 940.
- Spirit of Heroism is effect 2253, a Haste bonus for a duration from every hero's Spirit ability. Combat logs with 4
  deaths show it stays through the hero's death.

## Decision

- `Hero.SpiritAbilityBaseCost` is 100.0. `Hero.SpiritPointsPerSpiritRefund` is 1.0, and Rime sets its own value,
  `Rime.SpiritPointsPerRefund` 2.0.
- `Hero.TriggerSpiritRefund` rolls a Spirit Refund. On a trigger, Rising Spirit and the Spirit Points come at once and
  `OnSpiritRefund` is raised. A hero whose Spirit Refund comes from using an ability and not from spending a resource
  (Gunde: abilities that apply Rend) calls it with a null resource and gives its refund's other gains itself.
- `Hero.RisingSpiritDurationLimitSeconds` is 20.0, set on `Hero.RisingSpirit` as `ExtendedDurationLimitSeconds`.
- `Hero.SpiritOfHeroismEffectId` is 2253. `Hero.SpiritOfHeroism` has `KeepsOnDeath`.
- `Hero.ActivateSpiritOfHeroism` removes the `SpiritOfHeroismAuras` with Spirit of Heroism itself, at its actual expiry
  (`applied.ExpiresAt`). That expiry includes the server-frame lag.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.SpiritAbilityBaseCost`, `Hero.SpiritPointsPerSpiritRefund`,
  `Hero.TriggerSpiritRefund`, `Hero.RisingSpiritDurationLimitSeconds`, `Hero.RisingSpirit`,
  `Hero.SpiritOfHeroismEffectId`, `Hero.SpiritOfHeroism`, `Hero.ActivateSpiritOfHeroism`
- `src/FellowshipSim.Core/Heroes/Rime/Rime.cs`: `Rime.SpiritPointsPerRefund`
