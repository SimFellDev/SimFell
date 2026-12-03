# 0127. ModifierTimer is the game's dungeon modifier timer

Status: Accepted

## Context

The game times a periodic dungeon modifier with CRAbilityTask_ModifierCooldown::WaitForModifierTrigger (binary
0x145123770, build 26320967). Anomalous Orbs and Storm Shield both call it with OneTimeCooldown off, RespectBossWindow on
and BeginAfterDungeonStart on.

- Each wait is drawn uniformly from a minimum to a maximum (0x1451227D0). It starts at the dungeon's start, then at each
  trigger (0x14511F754).
- A wait due in a boss fight is queued for a window the boss opens (0x14511F670, CRGameModeBossComponent 0x14533B140).
  A boss's end drops it for a new draw (0x145337AC0).
- SetTimerPaused (0x145121B50) keeps the time left. The Anomalous Orbs Blueprint pauses the timer on combat end and
  resumes it on combat begin.

The boss's window time comes from the logs. Storm Shield charges with a boss in combat at both ends come a median 77.9 s
apart (36 gaps in the 8 downloaded Storm Shield fights with a boss gap; Ab1yCxVcNBHPz6t8 fight 7: 90.7 s, 7 gaps;
8vb2pTAhFQRcktaD fight 2: 100.0 s, 4 gaps): 12.4 s over the draw's mean of 65.5 s. Charges with no boss at either end
come a median 62.9 s to 67.9 s apart in each of the 9 fights.

## Decision

- `ModifierTimer` draws each wait uniformly from its minimum to its maximum, from the run's start and again from each
  trigger.
- A wait due in a boss fight waits `ModifierTimer.BossWindowWaitSeconds` (12.4) for the boss's window. A boss's end in
  that time drops the trigger for a new draw (`ModifierTimer.BossEnd`).
- With `ModifierTimer.Paused`, the elapsed time stops while the party is out of combat, from the first combat end on, and
  the time left stays.

## Code

- `src/FellowshipSim.Core/Dungeons/Affixes/ModifierTimer.cs`: `ModifierTimer.BossWindowWaitSeconds`,
  `ModifierTimer.Paused`, `ModifierTimer.Due`, `ModifierTimer.BossEnd`, `ModifierTimer.Changed`
