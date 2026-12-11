# 0289. Healing and player-hit tests hold the log evidence of absorb splits, Solaris and hits from players

Status: Accepted

## Context

- Hits with 2 or more absorbed parts have parts equal within 1 in 1,917 of 1,977 hits in 1cAfr4DvZKzMqV76 fight 10, 780
  of 905 in qrdKLXWa4yR81gHk fight 2 and 481 of 558 in d1LvbCpBWXRM8Hcm fight 14.
- Solaris deals a share of Xavian's overhealing on himself. Its amounts follow the rolls of his heals, and its times do not.
- The replay deals the hits on a tank from players from the log (`ReplayObservations.HitsFromPlayers`):
  - Aeona's Stagger ticks (1002696), with the tank as their source.
  - Xavian's Aura of Solace transfers (1002666), his own.
  - The tank's own ability IDs on itself in two Wraithtide Vault fights (3ZFzwxmn4JaYqR12 fight 1, CwmX2Tb8GA6hyc1v
    fight 8), and in 7 Meiko fights of patch 5.2.0. They are Wicked Thorns (effect 732, a passive of creature 128,
    Barbarous Lasher): TargetDamageReflect 0.15. In the 7 fights each of the 1,321 hits is within 5 ms of a hit of the
    Meiko on the Barbarous Lasher, and 1,279 are 0.15 of it with the absorbed events' amounts added.
  - A Sylvie's or a Vigour's on the tank (WnrgRFNvqPAhGVLD fight 7).
  - The tank's effect 1002942 on itself in Xul, The Blood Monolith fights (qfDZWM96TFN4tpca fight 5).

## Decision

- `HealingTests.N_Absorbs_Split_A_Hit_Equally` gives 1, 2 and 3 absorbs of scaler 0.5 a hit of 600. Each absorb takes an
  equal part and loses half its part.
- `HealingTests.Xavians_Damage_Rolls_Are_The_Same_With_And_Without_The_Heals_Rolls` compares the hits of a rolled and a
  scripted fight by name, time, amount and crit, with each Solaris amount read as 0.
- `HitsFromPlayersLogTests.The_Replay_Has_Each_Hit_From_A_Player` counts, per tank hero, the Stagger ticks, transfers,
  other hits from players, absorbed events and unpaired absorbed events over data/fights. Each hit's `absorbed` events pair
  with it as an enemy hit's do. An unpaired event belongs to a hit the log has no damage event of, to a transfer with
  no `absorbed` field, or to a transfer whose events another transfer of the same millisecond took. The expected counts are
  Meiko 2291, 0, 1320, 837, 45 on patch 5.2.0, and Helena 690, 0, 87, 1049, 244 and Xavian 1658, 6726, 899, 7064, 1427 on
  patch 0.5.1.0, before the pairing of reflected hits. Without the fights the test
  does nothing.

- `ReflectedHitTests` pairs a reflected hit, and leaves a hit with the `absorbed` or `unmitigatedAmount` field, with no hit on an
  enemy at its time, or of Aura of Solace at its limit.
- `AbsorbedPairingTests` checks the limit on every hit but the reflected ones.

## Code

- `tests/FellowshipSim.Tests/ReflectedHitTests.cs`: `ReflectedHitTests`
- `tests/FellowshipSim.Tests/HealingTests.cs`: `HealingTests.N_Absorbs_Split_A_Hit_Equally`,
  `HealingTests.Xavians_Damage_Rolls_Are_The_Same_With_And_Without_The_Heals_Rolls`
- `tests/FellowshipSim.Tests/HitsFromPlayersLogTests.cs`: `HitsFromPlayersLogTests.The_Replay_Has_Each_Hit_From_A_Player`
