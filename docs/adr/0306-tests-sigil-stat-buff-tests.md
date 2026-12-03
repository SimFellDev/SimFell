# 0306. Sigil stat buff tests force the proc and read the stat the sigil gives

Status: Accepted

## Context

- Hidden Power (sigil 1) tooltip: abilities have a chance to grant 1 stack of Hidden Power for 60 seconds. At 5 stacks it is consumed and
  Power Revealed is granted for 15 seconds, increasing Main Stat by 7.2% / 12.8% / 18.4% / 24% at ranks 1 to 4. Hidden Power stacks stop
  while Power Revealed is active. Casts during Power Revealed roll nothing, so the first cast after it rolls for the whole time since the
  roll that gave Power Revealed: 2.6 procs per minute times that many seconds.
- Inspired Allegiance (sigil 2) tooltip: abilities have a chance to reduce the Cooldown of the Weapon Ability by 1.5 / 4 / 6 / 8 seconds and
  grant you and 1 / 2 / 3 / 3 allies 6 / 10 / 13 / 17 Haste rating for 8 seconds (ranks 1 to 4).
- Patient Soul (sigil 46) tooltip: standing still for 3 seconds grants Patient Soul, raising Max Health by 5% and Expertise rating by 12 /
  22 / 32 / 42 (ranks 1 to 4), persisting 6 seconds after moving. The sim has no movement, so the hero stands still and has Patient Soul.
  Max Health counts in the sim through Ruby Storm's damage.
- Seized Opportunity (sigil 4) tooltip: every 20 Critical Strikes grant 21 / 39 / 57 / 75 Critical Strike rating (3.36% / 6.24% / 9.12% /
  11.96%) for 12 seconds (ranks 1 to 4), with no stacks gained while active. A crit rating point is 0.16% up to 10%, and beyond that
  diminishing returns keep 98% of each point.
- Vengeful Soul (sigil 5) tooltip: critical strikes can raise Main Stat by 3.0% / 5.1% / 7.2% / 9.3% for 8 seconds (ranks 1 to 4), and
  below 50% health the hero is also healed. Each crit can give the buff again, so the 8 seconds run from the last hit.
- A rating point is 0.16%. Tariq's Wild Swing never crits. Gunde's Double Strike crits twice a cast.

## Decision

- `SigilHiddenPower` forces the chance. `SigilHiddenPower.The_First_Roll_After_Power_Revealed_Counts_The_Time_Since_The_Roll_That_Gave_It`
  checks the sixth roll's chance against `HiddenPower.SigilProcsPerMinute` times the seconds since the fifth roll.
- `SigilInspiredAllegiance` forces the chance and checks the hero's own Haste and the weapon ability's cooldown.
- `SigilPatientSoul` checks the Expertise and the 5% Max Health through Ruby Storm's damage.
- `SigilSeizedOpportunity` forces every cast to crit on a bare hero with no crit chance, so the hero's crit chance is the sigil's. The
  rating comes on the 20th critical strike. Tariq casts Heavy Strike, and Gunde's Double Strike counts two crits a cast.
- `SigilVengefulSoul` checks the main stat gain, with Tariq's Heavy Strike as his crit.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Sigils/SigilHiddenPower.cs`: `SigilHiddenPower.The_First_Roll_After_Power_Revealed_Counts_The_Time_Since_The_Roll_That_Gave_It`
- `tests/FellowshipSim.Tests/Functional/Gear/Sigils/SigilInspiredAllegiance.cs`: `SigilInspiredAllegiance`
- `tests/FellowshipSim.Tests/Functional/Gear/Sigils/SigilPatientSoul.cs`: `SigilPatientSoul`
- `tests/FellowshipSim.Tests/Functional/Gear/Sigils/SigilSeizedOpportunity.cs`: `SigilSeizedOpportunity`
- `tests/FellowshipSim.Tests/Functional/Gear/Sigils/SigilVengefulSoul.cs`: `SigilVengefulSoul`
