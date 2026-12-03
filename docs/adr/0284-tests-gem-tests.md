# 0284. Gem tests read each node at the gem power that unlocks it

Status: Accepted

## Context

- Each gem colour has nodes at 80 / 600, 150 / 800, 300 / 1250 and 450 / 1500 gem power, rank I then rank II. Rank II
  replaces rank I.
  - Amethyst: Sealed Fate, Berserker's Zeal, Killer Instinct, Blessing of the Deathdealer, and Reaper's Reprieve, a heal.
  - Diamond: Harmonious Soul, Stoic's Teachings, Ancient's Wisdom, Tranquil Resolve (damage taken), and Blessing of the
    Artisan (relic cooldowns).
  - Emerald: First Strike, Vanguard's Resolve, Tactician's Accumen, Blessing of the Commander, and Sentinel's Bastion, a
    shield.
  - Ruby: Might of the Minotaur, Champion's Heart, Titan's Blood, Blessing of the Conqueror, and Unyielding Vitality, a
    heal.
  - Sapphire: Ancestral Surge, Mystic's Intuition, Oracle's Foresight, Blessing of the Prophet, and Resonating Soul
    (damage taken).
  - Topaz: Adrenaline Rush, Thief's Alacrity, Feline Grace, Blessing of the Virtuoso, and Rogue's Resurgence, a heal.
- A rating point is 0.16%. The bare hero has no crit chance, Expertise, Spirit or haste.
- The functional sim has no incoming damage, and its relics have no cooldowns.
- Gem power over 1500 in a colour unlocks no more nodes. Each point over gives 0.005% more Main Stat, summed over the
  colours. No Amethyst or Topaz node changes Main Stat.
- Titan's Blood gives 3% more Stamina (9% at rank II). Health grows with the Stamina part of it alone: the hero's base
  health stays.
- The hero's Rising Spirit adds Main Stat, and a Spirit Refund adds Spirit.

## Decision

- Each gem test reads a node at the gem power that unlocks it against the power just below, so the other nodes cancel.
- The gem tests assert the nodes that change damage, stats, Spirit and cooldowns.
- `GemOvercap` uses Amethyst and Topaz power over 1500 and expects 0.005% more Main Stat per point.
- `GemRuby` expects Titan's Blood to raise the Stamina part of health and to keep the base health.
- `GemSapphire`'s Ancestral Surge Main Stat test and its Spirit of Heroism duration test force `Hero.SpiritRefundProc`
  off.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Gems/GemAmethyst.cs`: `GemAmethyst`
- `tests/FellowshipSim.Tests/Functional/Gear/Gems/GemDiamond.cs`: `GemDiamond`
- `tests/FellowshipSim.Tests/Functional/Gear/Gems/GemEmerald.cs`: `GemEmerald`
- `tests/FellowshipSim.Tests/Functional/Gear/Gems/GemOvercap.cs`: `GemOvercap`
- `tests/FellowshipSim.Tests/Functional/Gear/Gems/GemRuby.cs`: `GemRuby`
- `tests/FellowshipSim.Tests/Functional/Gear/Gems/GemSapphire.cs`: `GemSapphire`
- `tests/FellowshipSim.Tests/Functional/Gear/Gems/GemTopaz.cs`: `GemTopaz`
