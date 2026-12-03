# 0276. WeaponChronoshift checks the pulses and Asha's Arcane Embrace on Rime, Ardeos and Elarion

Status: Accepted

## Context

Chronoshift (Asha's Chronoshift Spire) is a 1 second cast, then a 3 second channel pulsing at nearby enemies every 1.5 seconds shortened by
haste, while Asha's Arcane Embrace halves damage taken and speeds up other cooldowns. Rime, Ardeos and Elarion can have it. It pulses as its
channel starts, then every period, and once more as the channel ends when that falls between two pulses: 3 pulses at no haste, 4 at 20% or
50% haste. The first pulse comes a server frame (0.033 seconds) after the channel starts. From combat logs: when the channel ends between two
pulses, the last pulse deals the share of a pulse equal to the time since the previous pulse over the period. At 20% haste pulses come every
1.25 seconds, and a last pulse 0.5 seconds after the one before deals 40% of a pulse. Asha's Arcane Embrace gives +700% cooldown
acceleration: other cooldowns recover 8 times as fast during the channel, so its 3 seconds take 24 seconds off them.

## Decision

- Every theory runs over Rime, Ardeos and Elarion. `WeaponCooldowns` has Chronoshift's cooldown. The barrier's tests check its duration and
  its cooldown acceleration.
- `WeaponChronoshift.Chronoshift_Pulses_As_The_Channel_Starts_Then_Every_1_5_Hasted_Seconds_And_As_It_Ends` checks pulse times within 0.05
  seconds.
- `WeaponChronoshift.Chronoshifts_Last_Pulse_Deals_Its_Share_Of_A_Pulse` checks the last pulse's share at 20% haste.
- `WeaponChronoshift.Ashas_Arcane_Embrace_Makes_Other_Cooldowns_Recover_8_Times_As_Fast` checks a major cooldown ready at its cooldown less
  3 x (8 - 1) seconds.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Weapons/WeaponChronoshift.cs`: `WeaponChronoshift.Chronoshift_Pulses_As_The_Channel_Starts_Then_Every_1_5_Hasted_Seconds_And_As_It_Ends`, `WeaponChronoshift.Chronoshifts_Last_Pulse_Deals_Its_Share_Of_A_Pulse`, `WeaponChronoshift.Ashas_Arcane_Embrace_Makes_Other_Cooldowns_Recover_8_Times_As_Fast`
