# Cithrel: mechanics in the combat logs

Cithrel is creature 170 (`FK_BossElfDragon`), the final boss of Cithrel's Fall. The 10 whole-fight files with Cithrel are at
difficulties 29 to 47. `data/research/tank-healer/wp18/cithrel.cs` prints each fight's casts, and `cithrel.txt` is its
output. Times are seconds from Cithrel's first damage event.

## Prvc4XmbdHBaVRKy fight 12 (difficulty 44, Helena the tank)

| Ability | Casts (begincast for a cast, cast for an instant) | Target |
| --- | --- | --- |
| Breath of Al'zerac (763) | 12.0, 37.0, 62.0, 87.1; in Enraged 99.3, 119.3, 139.3, 159.4, 180.4, 202.1 | Helena |
| Path to Oblivion (764) | 18.1, 41.2, 65.6; in Enraged 104.4, 126.3, 148.2, 170.1, 192.0, 213.9 | a member that is no tank |
| Maelstrom (759) | 25.0, 50.0, 75.0; in Enraged 113.3, 133.8, 154.3, 174.8, 195.3 | none |
| Bloodhunter's Mark (71) | 48.1, 73.1; in Enraged 110.8, 130.8, 150.9, 172.4, 194.3 | a random member |
| Bloodhunt (761) | 53.6, 78.6; in Enraged 115.3, 135.9, 156.4, 177.0, 198.8 | none |
| Draconic Frenzy (765) | 90.6 (health 49.0%) | none |

Cithrel dies at 214.9 s.

## Rules

- **Breath, Maelstrom, Mark, Bloodhunt and Frenzy start their cooldowns at their cast's start.** Breath begins each 25.0 s
  in the default phase and each 20.0 s in Enraged, with its 1.5 s cast inside the cooldown. Path to Oblivion starts its
  cooldown at its cast's end: 21.1 + 20 = 41.1 against 41.2. The graphs commit Breath, Maelstrom, Mark, Bloodhunt and
  Frenzy before their casts, and Path from its cast's end.
- **Breath holds Cithrel for 2 s after its cast.** Path to Oblivion is ready at 64.2 s and begins at 65.6 s, 3.5 s after the
  Breath of 62.0 s (Prvc4XmbdHBaVRKy fight 12, Fc8v6yWxD14GQMnV fight 19).
- **Bloodhunt casts 5.5 s after each Mark, and 4.5 s in Enraged.** These are the slot's initial cooldowns, from the Mark's
  cast. In D1fBhVPkwYKXWbpr fight 1 a Mark of 72.8 s precedes the Frenzy of 74.5 s. Its Bloodhunt casts at 81.7 s, 4.5 s
  after the Enraged phase begins (77.2 s).
- **Draconic Frenzy casts as Cithrel's health falls under 50%, once the ability in progress ends.** Cithrel's health is
  49.0% to 50.0% at Frenzy's begincast in every fight. Frenzy follows a Path to Oblivion's cast end at once in
  Hzc78X3TFPvMVnhb fight 3 (68.3 s), PFtrX9RZJxmv1QfT fight 2 (93.3 s) and qrdKLXWa4yR81gHk fight 2 (93.6 s).
- **The Enraged phase begins 0.7 s after Frenzy's cast end.** Each Enraged slot's first cast is its initial cooldown
  later: Breath at +6, Path at +11, Mark at +17.5 and Maelstrom at +20. In Prvc4XmbdHBaVRKy fight 12 the cast ends at
  92.6 s, so the phase begins at 93.3 s, and Breath is at 99.3 s, Path at 104.4 s, Mark at 110.8 s and Maelstrom at
  113.3 s.
- **Casts are 30% faster in Enraged.** Path to Oblivion's 3 s cast takes 2.3 s and Breath's 1.5 s takes 1.2 s. The slot
  timers keep their seconds.
- **Breath hits the tank, and Path to Oblivion a member that is no tank.** Maelstrom and Bloodhunt have no target in the
  log.

## Health

Cithrel's health in the logs falls faster before 50% than after: 50.7% at 87.1 s of 214.9 s in Prvc4XmbdHBaVRKy fight 12.
A dungeon text's enemy loses health in a straight line to its `dies`, so a sim's Frenzy comes at half of that time.
`CithrelScriptTests` lists the log's Frenzy, the sim's half-health time and the sim's Frenzy for each fight.
