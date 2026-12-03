# 0110. Ruby's Might of the Minotaur, Essence of the Conqueror and Titan's Blood follow the game data and logs

Status: Accepted

## Context

Essence of the Conqueror is effects 1951 and 1952: "Your Damage, Healing, and Absorbtion is increased by 5%" and 15%.
Combat logs, the heals of Radiant Blast and Circle of Light over the engine's with DamageScale alone, 24 Vigour slices:
1.010 with no Essence (12,460 heals), 1.058 under 1951 (4,561) and 1.166 under 1952 (775).

Might of the Minotaur is Ruby node 296, and node 297 at rank II. Its game text is "while you are above 80% health". Combat
logs, Rime's combatantinfo in the 15 fights of `docs/accuracy/rime-accuracy-v1.md`: Intellect over (hero
`baseAttributes` Intellect + gear Intellect + Champion's Heart + Stoic's Teachings) is a lower ratio without Ruby
(GWChJ8P7tn6fHgV3 #20, #22: Mote of Creation, effect 3085), higher with node 296 (4Ln6PQZCRzc7Wpta #77, D1fBhVPkwYKXWbpr
#1, N18KtgP3rvpYGm24 #27, XNpG3AYWM8rq2zwx #19) and highest with node 297 (NhBnFXmy3bJg9Cav #32, #33). The aura's first
logged event is its removal in every such fight, so it was up as the fight began.

Titan's Blood is effects 1925 and 1926: Stamina Multiplicitive 1.03 and 1.09, infinite. Stamina raises max health.

## Decision

- `Ruby.Conqueror` gives Essence of the Conqueror the modifiers DamageScale, HealScale and OutgoingAbsorptionMultiplier,
  each MultiplyCompound.
- `Ruby.BindNode` adds Might of the Minotaur's aura to `Hero.SituationalAuras`, so a fight starts with it up at full
  health.
- `Ruby.BindMight` applies or removes the active rank's aura at each crossing of `HealthThreshold`. A replay
  (`Hero.FollowsLog`) takes the aura from the log's events, and a crossing of the replay's health has no effect on it.
- `Ruby.BindNode` multiplies `Stats.StaminaMultiplier` by 1 + Titan's Blood's `StaminaIncrease`.

## Code

- `src/FellowshipSim.Core/Customization/Gems/Ruby.cs`: `Ruby.Conqueror`, `Ruby.BindNode`, `Ruby.BindMight`
