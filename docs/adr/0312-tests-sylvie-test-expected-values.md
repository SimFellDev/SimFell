# 0312. SylvieTests' expected values are game data products at 300 Intellect

Status: Accepted

## Context

`SylvieTests.Fight` builds a Sylvie of 300 Intellect with no Expertise, Haste or crit rating, and the Blue Flutterfly on
her: Fluttercall: Embrace is x1.5 on Flutterfly Healing and x0.8 on every Mana cost. Game data has the base Mana costs 39
(Fluttercall: Heal), 61 (Restore Life) and 79 (Life Petal), and the coefficients x Intellect: Fluttercall: Heal 1.815,
Restore Life 3.556 and 0.91, Life Petal 5.899, Bloomin' Boomshrooms 2.31, Natural Protector 17.55.

## Decision

Each expected value of `SylvieTests` is that product:

- Mana costs under the Blue Flutterfly: 39 x 0.8 = 31.2, 61 x 0.8 = 48.8, 79 x 0.8 = 63.2. The overcharged Fluttercall: Heal
  of Flutterswift with Synchronized Fluttering, four Fluttercall: Heal, costs 39 x 2 x 0.8 = 62.4. Every Other Flutter
  makes Restore Life 61 x 0.8 x 0.75 = 36.6.
- A Fluttercall: Heal tick is 1.815 x 300 x 1.5 = 816.75, at 3, 6, ... 30 s: 10 ticks.
- Restore Life's direct heal is 3.556 x 300 x 1.5 at 2 s. Its heal over time is 0.91 x 300 x 1.5 = 409.5 every 1.5 s, 10
  ticks.
- `LifePetal.Wane` reads at least 0.01 of the petal's lifetime: `LifePetal.Wane(0)` is 1 - 0.68 x 0.01 = 0.9932.
- A Heart Bloom pulse at 4 s heals 816.75 x 0.08 (the store scalar) = 65.34 on each member.
- One Prickly Vine adds 0.03 to Flutterfly Healing: 1.5 x 1.03.
- With Nurtured Haven, the Life Petal withers at 14.5 s, the Heart Bloom at 16 s and the Prickly Vine at 29.6 s, each once.
  They take 2, 3 and 1 s off Safe Haven's cooldown.
- Bloomin' Boomshrooms: seven Boomshroom explosions, and a heal of 2.31 x 300 = 693 on a member for each of the first five.
- Natural Protector's absorb is 17.55 x 300 = 5,265 for 18 s on each member drawn, 3 on average.
- Unyielding Bloom at 4 s: each healed member is at full health, so the pulse is all overheal and the absorb is half that
  overheal x (1 + Expertise) x the member's IncomingAbsorptionMultiplier. The pulse is 0.08 of the 3 s tick. The absorb's cap
  is 10 x 300.

## Code

- `tests/FellowshipSim.Tests/SylvieTests.cs`: `SylvieTests.Fight`, `SylvieTests.Sylvie_Has_Her_Record_And_Mana`,
  `SylvieTests.Fluttercall_Heal_Ticks_Every_3_Seconds_Until_Called_Away`,
  `SylvieTests.Flutterswift_Ticks_Twice_As_Fast_For_12_Seconds_And_Synchronized_Fluttering_Sends_Four`,
  `SylvieTests.Restore_Life_Heals_After_2_Seconds_And_Over_15_Seconds`,
  `SylvieTests.Life_Petal_Wanes_Linearly_To_0_32_And_Leaves_Two_Boomshrooms`,
  `SylvieTests.Heart_Bloom_Pulses_Its_Store_Of_Flutterfly_Healing`,
  `SylvieTests.Prickly_Vine_Throws_From_1_6_Seconds_And_Raises_Flutterfly_Healing`,
  `SylvieTests.Nurtured_Haven_Takes_1_2_And_3_Seconds_Off_Safe_Haven_As_A_Vine_A_Petal_And_A_Bloom_Wither`,
  `SylvieTests.Bloomin_Boomshrooms_Heals_For_The_First_5_Boomshrooms_Of_A_Cast`,
  `SylvieTests.Safe_Haven_Gives_40_Percent_Healing_Taken_And_Natural_Protector_Shields`,
  `SylvieTests.Symbiosis_Shimmering_Wings_And_Every_Other_Flutter_Take_Effect`,
  `SylvieTests.Unyielding_Bloom_Turns_Half_The_Pulses_Overheal_Into_An_Absorb`
