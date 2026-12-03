# 0321. Vexira's Venom refresh cases are logged refreshes of Mara

Status: Accepted

## Context

`VexirasVenom.RefreshedTick` gives the tick of a venom refreshed by a crit. Each case of the test is one logged refresh of
Mara's, with the tick, the crit, the time left, the time to the next tick, the time since the last tick and the logged
tick:

- T2qLPpmMkrAtJ9B1 fight 18 @ 31.671, enemy 7.1: 1,787, 15,061, 3.931, 1.401, 0.335, logged 2,506. The next tick and the
  ticks after it are in the time left.
- 3M2vWr8taxVfTQFY fight 53 @ 17.862, enemy 98.1: 1,321, 13,122, 3.923, 1.738, 0.200, logged 2,043.
- 3M2vWr8taxVfTQFY fight 53 @ 28.997, enemy 96.1: 2,506, 20,136, 0.377, 1.305, 0.472, logged 2,006. The time left ends
  before the next tick.

## Decision

`VexirasVenomTests.A_Refresh_Spreads_The_Ticks_Left_And_The_Crit_Over_The_Ticks_Of_A_New_Venom` has the three refreshes
as its `InlineData` rows: one refresh with the next tick inside the time left, one with the time left ending before the
next tick. Each result is within 1% of the logged tick.

## Code

- `tests/FellowshipSim.Tests/VexirasVenomTests.cs`: `VexirasVenomTests.A_Refresh_Spreads_The_Ticks_Left_And_The_Crit_Over_The_Ticks_Of_A_New_Venom`
- `src/FellowshipSim.Core/Customization/Legendaries/VexirasVenom.cs`: `VexirasVenom.RefreshedTick`
