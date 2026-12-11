# Action lists

This page has the **Action lists** page's editor, the action list text and the **APL Debugger**.

## Edit action lists

The **Action lists** page edits an action list without writing its text. Each action has an
ability, a condition, a target and a comment; drag the handle or use the arrows to change the order. An action's **Type**
is an ability to cast, **Run action list** or **Call action list** with the list to run, **Switch target** with the
enemy the hero targets from then on, or **Set a variable** with the
variable's name, its op (set, add to, subtract from or reset), its value and its default at the start of each fight;
conditions read the variable as `variable.<name>`. An ability's **Timing** switches are **Use off the global cooldown**
(`use_off_gcd=1`) and **Use while casting** (`use_while_casting=1`). A channeled ability also has **Interrupt if**
(`interrupt_if=`) and, once it has a condition, the **Interrupt immediately** switch (`interrupt_immediate=1`). The
condition, a target's **Target by**, **Interrupt if** and a variable's value each have **Builder** and **Text**. Each name in a
condition has a colour for its kind (buff, debuff, cooldown, resource), and a wavy underline marks a name the hero
does not have. Conditions in the editor chain with `and`, `or` and `not`; the text has `&`, `|` and `!`. A `&`, `|`
or `!` typed in the editor becomes its word when you leave the field. Parentheses stay as written. **Builder** shows a
condition as rows: each row has its `and` or `or`, its `not`, and a value compared in turn to further values. A
**Group** is a box of rows in parentheses; its chevron closes it to one line of its text, and **Close all groups** closes
every group. Each value is terms joined by `+`, `-`, `*`, `%` or `%%`. Each term's picker lists the names by kind (buff,
debuff, dot, cooldown, action, resource, fight value, party member value, buff on party member, value of the action itself, talent, blessing, legendary, weapon
trait, weapon, enemies with a debuff, variable, previous action; a debuff's and a dot's properties include the shortest and
longest time remaining on any enemy, `min:` and `max:`), then **Number** and **Group** for a condition in
parentheses, then each **Function**, then `not` or `-` before the term; typing filters the list. A function takes the term
as its first argument and shows each argument in its own box. The empty select after a value adds a term, a comparison, or inside
parentheses an `and` or `or` row; an emptied operator or comparison removes its term or value. **Text** shows the
condition as text. Typing a name, a `.` or Ctrl+Space lists the names that fit; Enter or Tab writes the one picked.
**Action list text** has the text of the list, coloured and completed as a condition is, with each name the hero does not have and the first line
that does not parse marked. An edit there goes into the editor once it parses. **Save** writes `data/apls/<hero>/<name>.simc` in the desktop app. In the web
app, **Save** writes one of your own lists in `data/visitors/<visitor id>/apls/`, and **Saved** also lists the shared
lists in `data/apls/`, marked "shared". A shared list loads into the editor, and saving it makes your own copy.

A target picks the enemy for the cast, written `target_if=` in the text:

- `target_if=min:debuff.<name>.remains`: the enemy with the lowest value (`max:` for the highest)
- `target_if=debuff.<name>.down`: the first enemy where it is true; the action is skipped when there is none

`target.*` and `debuff.*` in the action's `if` read the enemy picked.

An ability with a party member target (Xavian's Brilliant Flare) picks a member of the party with `target_if`. The
expression and the action's `if` read the member through `member.*`:

- `target_if=min:member.health.pct`: the living member with the lowest health, the hero included (`max:` for the highest)
- `target_if=member.role.tank`: the first living member in party order where it is true; the action is skipped when there
  is none
- no `target_if`: the hero

An ability that damages an enemy or heals an ally (Twilight Skybolt) heals a party member with `target_ally=1`, and picks
the member as above (`twilight_skybolt,target_ally=1,target_if=min:member.health.pct,if=party.health.pct.min<70`).
Without `target_ally=1`, it damages an enemy. The action list text marks `target_ally=1` on an ability that heals no ally.

An ability that targets a dead member has the dead members as its candidates, and with no `target_if` it targets the first
dead member. Its action is ready only while a member is dead. Outside such an action, `member.*` reads the hero. The
**Target** of such an action in the editor lists the party member picks. The values of `member.*` are:

- `member.health.pct` and `member.health.deficit`: the member's health in percent of its max health, and its missing health
- `member.absorb`: the sum of the amounts left on the member's absorbs
- `member.role.tank`, `member.role.healer`, `member.role.dps` and `member.is_hero`: 1 or 0
- `member.buff.<aura>.up` and `member.buff.<aura>.remains`: an aura on the member
- `member.incoming_damage_<n>s`, `member.incoming_hits_<n>s` and their `.pct` forms: the member's values of
  `incoming_damage_<n>s` and `incoming_hits_<n>s` below, in percent of the member's max health for `.pct`

These values read the hero's health and the party:

- `health`, `health.max`, `health.pct` and `health.deficit`: the hero's health, max health, health in percent, and missing
  health
- `absorb`: the sum of the amounts left on the hero's absorbs
- `incoming_damage_<n>s`: the health the hero lost to enemy hits in the last n seconds, after mitigation and absorbs. A hit
  leaves the value n seconds after it lands. `incoming_damage_<n>s.pct` is that amount in percent of the hero's max health
  (`incoming_damage_5s.pct>30`)
- `incoming_hits_<n>s`: the damage of the enemy hits on the hero in the last n seconds, after mitigation and before
  absorbs: the health lost and the part the absorbs took. `incoming_hits_<n>s.pct` is that amount in percent of the hero's
  max health (`incoming_hits_5s.pct>100`)
- `party.size`, `party.alive` and `party.dead`: the party's members, its living members and its dead members, the hero
  included
- `party.health.pct.min` and `party.health.pct.avg`: the lowest and the mean health in percent of the living members, 0
  with none alive
- `party.below.<n>`: the living members under n% health (`party.below.50>=2`)
- `party.deficit`: the sum of the living members' missing health
- `tank.health.pct` and `healer.health.pct`: the health in percent of the first living member of that role, 100 with none
- `tank.incoming_damage_<n>s`, `tank.incoming_hits_<n>s` and their `.pct` forms: the values of `incoming_damage_<n>s` and
  `incoming_hits_<n>s` for the first living member with the tank role, 0 with none (`tank.incoming_damage_3s.pct>40`)

The hero's target is one enemy until that enemy dies, and then the first enemy in combat. `switch_target` (**Switch
target** as the action's **Type**) sets the target to its `target_if` pick among the enemies in combat, and casts nothing:

- `switch_target,target_if=target.is_boss`: the first boss in combat is the target from this action on
- `switch_target,target_if=max:target.health.pct,if=active_enemies>1`: with two enemies or more in combat, the enemy with
  the most health is the target

The decision goes on at the next action, and the actions after it read the new target. The target stays that enemy until it
dies or another `switch_target` runs. The action's `if` reads the enemy picked. The target stays as it is when no enemy
is in combat, when the expression is true for no enemy (the first form), when the `if` is false, and when the pick is the
target already. A decision while a cast or a channel runs skips the action.

A decision runs whenever the hero is free to cast. Two options of an ability action add decisions while a hold runs, as
in SimulationCraft:

- `use_off_gcd=1`: the action is a candidate while the global cooldown runs (Ardeos's `incinerate,use_off_gcd=1`)
- `use_while_casting=1`: the action is a candidate while a cast or a channel runs, for an ability off the global cooldown
  (Rime's `ice_blitz,use_while_casting=1`)

Without them, the action waits for the global cooldown, the cast or the channel to end. An auto attack (`attack`, Elarion's
`shoot`) swings during the global cooldown without `use_off_gcd=1`.

An action of a channeled ability stops the channel it started part way through with `interrupt_if=<expression>`, as in
SimulationCraft: the channel stops when the expression is true and an ability action above the channel's line is ready
to cast. The scan for that action starts at the default list and enters `run_action_list` and `call_action_list` lists
as a decision does; it ends at the channel's line. A `variable` action keeps its value through the scan, and the
decision after the interrupt sets it. The check runs right after each tick of the channel, once the global
cooldown has ended. With `interrupt_immediate=1`, the channel stops the moment both are true, with no wait for a tick or
the global cooldown. The next decision runs
as the channel stops, with no reaction to the channel's end. The expression reads these values of the action's own
channel:

- `ticks`: the ticks of the channel so far, for a channel with ticks
  (`actions+=/chronoshift,interrupt_if=ticks>=1,interrupt_immediate=1`)
- `after_sec`: seconds since the channel started, after the ability's cast time (`interrupt_if=after_sec>=1.5`)
- `after_pct`: the part of the channel's duration gone, in percent (`interrupt_if=after_pct>=50`)

Any condition reads the same values of a channel as `channel.<ability>.ticks`, `channel.<ability>.after_sec` and
`channel.<ability>.after_pct`, each 0 while that channel does not run (Rime's
`ice_blitz,use_while_casting=1,if=channel.freezing_torrent.ticks>=2`). The action list text marks `interrupt_if` on an
ability with no channel, and `ticks` on a channel with no ticks.

Conditions also have these values and functions:

- `prev.<ability>`: 1 when the last cast the hero started is that ability (`prev.frost_bolt`)
- `prev_gcd.<ability>`: 1 when the last cast the hero started on the global cooldown is that ability. A cast off the global
  cooldown (Ice Blitz) leaves it as it is (`prev_gcd.frost_bolt`)
- `debuff.<name>.oldest.remains` and `debuff.<name>.newest.remains` (and `.refreshable`): the application applied first or
  last, for a debuff whose every application runs on its own (`debuff.engulfing_flames.oldest.remains`)
- `min:debuff.<name>.remains` and `max:debuff.<name>.remains`: the shortest or longest remaining time of any application on
  any enemy in combat. Enemies without the debuff are left out. With no application anywhere, `min:` is a very large
  number and `max:` is 0 (`incinerate,if=min:dot.engulfing_flames.remains<gcd`)
- `abs(x)`, `ceil(x)`, `floor(x)`, `round(x)`, `min(a, b, ...)` and `max(a, b, ...)`
- decimal numbers (`1.5`, `.25`)

Each decision starts at the default list (`actions+=/`). **Add action list** adds a named list (`actions.aoe+=/`), and an
action's **Type** runs it:

- `run_action_list,name=aoe`: `aoe` runs, and the actions after this one do not
- `call_action_list,name=aoe`: `aoe` runs, then the next action when nothing in `aoe` is cast

Both take an `if` like any other action. A list the decision is already in is skipped. A list named by
`run_action_list` has a warning until it has an action that is always ready: an ability with no cooldown and no cast
requirement (Frost Bolt for Rime), with no condition or target.

## Relic powers

Every hero has the relic powers as abilities, cast from an action list by their names: `rejuvenate`, `obsidian_skin`,
`sanctuary` and `revive`. The Diamond gem's Blessing of the Artisan shortens a relic cooldown.

| Power | Effect | Cooldown |
| --- | --- | --- |
| `rejuvenate` | Heals the hero for 40% of its max health. | 120 s |
| `obsidian_skin` | The hero takes 30% reduced damage for 9 s. | 60 s |
| `sanctuary` | Each living party member takes 15% reduced damage for 15 s. | 180 s |
| `revive` | Brings a dead party member back at 40% of its max health after a 2 s cast. | 300 s |

`rejuvenate`, `obsidian_skin` and `sanctuary` are castable during the global cooldown.

## Debug an action list

The **APL Debugger** fights one fight of a build with an action list and keeps every decision. Two buttons open it:

- **Replay in debugger** on a sim result fights the sim's typical fight again: the run's build and action list, the
  sim's settings, and the typical fight's seed. The message says whether the fight's casts are the typical fight's. A
  sim saved before sims kept their settings has the button off; run it again to replay it.
- **Debug** in the APL Editor opens the list as it is in the editor, unsaved edits included. **Player profile** picks
  the build: the Sim page's build of the list's hero, a saved build or a new build. The **Fight** and **Fight settings**
  cards are the Sim page's Modes tab's, with settings of their own. **Fight settings** also has the **Seed**: any 32-bit
  integer, 1 at first, and **Randomise** picks one from the current time. **Run fight** fights the first fight of a sim
  with that seed.

Each decision shows its time, the ability it cast and its target, and the action lines it read in order, indented for
each list entered. Each line has its outcome: **Cast**, **Condition false**, **Not ready** (a cooldown, a resource or a
cast already running), **No target**, **Cast refused**, a variable's value, a list **Entered**, or for a `switch_target`
**Target switched to** the enemy or **Target kept**. A line opens to show
its condition as a tree of expressions with each one's value, and its `target_if` value at each enemy, or at each party
member for an ability with a party member target. A side of
`&` or `|` the decision never read shows as not read. A **Cast refused** line opens to the engine's reason, such as the
global cooldown, or to each proc gained inside the proc reaction time. Beside the lines are the hero's resources, health, absorbs, buffs, the global cooldown left, cooldowns and variables,
each enemy's health and debuffs, and in a fight with a party each member's health, absorbs, role and auras, before the cast. **Previous** and **Next** (or the arrow keys) step one decision;
**Previous cast** and **Next cast** step to the next decision that cast, and **Go to** (seconds or `m:ss`, then Enter) shows the last decision at or before that time.
