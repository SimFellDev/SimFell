# 0308. SimReportTests' timeline and hit bounds

Status: Accepted

## Context

- The timeline's `DamageLow` and `DamageHigh` band holds the middle 90% of fights. Early in a fight most fights have dealt
  nothing yet, so the mean can lie above the band.
- Fights in a sim differ little, because each hit deals its expected damage. The band is single precision.
- The typical fight run again has one hit per Frost Bolt cast. The last cast can hit after the fight ends.

## Decision

- `SimReportTests.The_Timeline_Ends_At_The_Mean_Damage_Inside_Its_Band` checks the band's order at every second, and the
  final mean damage inside the band with a slack of 0.001 of that damage.
- `SimReportTests.The_Hits_Are_The_Typical_Fights_Hits_In_Order` expects bolts - 1 to bolts Frost Bolt hits.

## Code

- `tests/FellowshipSim.Tests/SimReportTests.cs`: `SimReportTests.The_Timeline_Ends_At_The_Mean_Damage_Inside_Its_Band`,
  `SimReportTests.The_Hits_Are_The_Typical_Fights_Hits_In_Order`
