# 0180. Proc evidence windows of the DPS heroes' procs come from their combat logs

Status: Accepted

## Context

- Emerald Judgement's proc (a spike) lands in the graph run of its roll with no delay. In the 23 Mara fights of
  data/fights nearly every spike is logged in the row before a hit on its enemy. An engine hit lands up to a frame from
  its log hit (T2qLPpmMkrAtJ9B1 fight 18: Seething Poison in the engine, spike and log hit; 3M2vWr8taxVfTQFY fight 53:
  spike, Queen's Fang). A window of a frame either side matches more spikes than a window of none. A periodic tick lands
  over a frame from its log hit. On the 78 fights of Rime, Ardeos, Tariq, Gunde and Elarion two frames either side match
  more spikes than one.
- A damage over time proc's first tick comes one hasted period after the proc.
- Kindling applies or refreshes the burn on its enemy after the triggering effect's visual delay. In Rime's logs many
  applications come in the millisecond of a hit on the enemy, and more come soon after one.
- A Blood Feather picked up is a stack of Owed in Blood in the log.
- Avalanche rolls as a comet strikes (`IceComet.DamageId`). Its own comets strike some server frames later.
- Cold Shower's comet strikes `ColdShower.ImpactDelaySeconds` after the tick that rolled it, and is logged within a
  server frame of that time.
- `CoalescingFrost.DoubleStackProc` is a Freezing Torrent crit adding extra stacks of Coalescing Frost at once.
- Pyrophibian Frenzy's frog makes its first attack after the tick that spawned it, then more attacks a fixed number of
  server frames apart. Frog Squad is in every logged build with the talent.
- A Fire Frogs cast's frogs make their first attacks later than Pyrophibian Frenzy's frog.
- The enemy Pyromania chose (`Pyromania.TargetProcKey`) gains Engulfing Flames at the cast.
- Spontaneous Combustion takes the tick past full crit chance, so the tick is a grievous crit. The engine's ticks drift
  from the log's as haste changes.
- Them Bones takes Skull Crusher past full crit chance, so its hits are grievous crits. Nothing else gives Skull Crusher
  grievous crits.
- A free Chain Lightning's first hit is logged later after the proc than after a cast in the engine. Its bounces are
  logged a server frame or two apart. Ace of Spades' chain starts on the enemy the proccing hit struck. Blood & Thunder's
  chain mostly starts elsewhere, off Heavy Strike's target (q3y7pWgXrjN2dftw fight 12).
- Perfect Storm's extra kick is 0.40 s after the Lashing Stormkick that procced it, on every enemy the kick struck.
- Corrosive Spill's first tick comes one hasted period after the proc.

## Decision

- `EmeraldJudgement.ProcKey`: a window of 2 `PeriodicEffect.ServerFrameSeconds` either side of the roll.
- `Kindling.ProcKey`: `DelaySeconds` 0.45 and `EnemyDebuffApplied`.
- `Gunde.FeatherProcKey`: the proof is an `OwedInBlood.Buff` stack, and a replay follows the log's stacks.
- `Avalanche.ProcKey` and `Avalanche.SecondProcKey`: the evidence is delayed 0.25 s (first comet) and 0.42 s (second
  comet).
- `ColdShower.ProcKey`: the window is `ColdShower.ImpactDelaySeconds` plus or minus `PeriodicEffect.ServerFrameSeconds`.
- `CoalescingFrost.DoubleStackProc`: a `StackJump` of 2.
- `PyrophibianFrenzy.ProcKey`: `DelaySeconds` 1.35, `MinDelaySeconds` 1.15, and `FollowingHits` counts the further
  attacks.
- `FireFrogs.ConjuredProcKey`: `DelaySeconds` 2.8 and `MinDelaySeconds` 1.5. A Fire Frogs cast's attacks are therefore
  no proof of Pyrophibian Frenzy's proc.
- `Pyromania.TargetProcKey`: a `StackJump` of 1 on `EngulfingFlamesDot`.
- `SpontaneousCombustion` procs: `HitTypeGrievousCrit`, `DelaySeconds` 0.35, `MinDelaySeconds` -0.35.
- `ThemBones.ProcKey`: `HitTypeGrievousCrit` is proof of the proc.
- `BloodAndThunder.ProcKey` and `AceOfSpades.ProcKey`: `DelaySeconds` 0.55, `MinDelaySeconds` 0.45 and
  `QuietBeforeSeconds` 0.1, so a chain's first hit has no hit shortly before it and bounces are no proof of another
  proc. `AnyEnemy` is on Blood & Thunder alone.
- `PerfectStorm.ProcKey`: `PerfectStorm.DamageId`, `DelaySeconds` 0.45, `MinDelaySeconds` 0.35.
- `CorrosiveSpill.ProcKey`: `DelaySeconds` 1.6, `MinDelaySeconds` 0.8.

## Code

- `src/FellowshipSim.Engine/Replay/ProcEvidence.cs`: `ProcEvidence.All`
