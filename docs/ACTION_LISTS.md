# Action lists

An action list is the `actions` lines of a `.simc` profile, in SimulationCraft's style. The **APL Editor** page edits one
as rows (**Builder**) or as **Text**, with completion on Ctrl+Space. A wavy underline marks a name the hero does not have.

The engine runs a decision whenever the hero is free to cast: the first action from the top that is ready with a true
`if` is cast.

```
actions=call_action_list,name=aoe,if=active_enemies>=3
actions+=/ice_blitz,use_while_casting=1,if=channel.freezing_torrent.ticks>=2
actions+=/frost_bolt
actions.aoe=ice_comet
```

A condition names the hero's own things: `buff.<name>.up`, `.stack` and `.remains`, `debuff.<name>`, `cooldown.<ability>`,
`action.<ability>`, `talent.<name>`, a resource by its name and `variable.<name>`. Completion lists every name and property.
It has `&`, `|`, `!`, comparisons, `+`, `-`, `*`, `%` (divide), `%%` (modulo) and the functions `abs`, `ceil`,
`floor`, `round`, `min` and `max`.

**Save** writes `data/apls/<hero>/<name>.simc` in the desktop app and `data/visitors/<visitor id>/apls/` in the web app.
A list marked "shared" is one of `data/apls/`; saving it makes your own copy.

## Actions

| Action | Effect |
| --- | --- |
| `<ability>` | casts the ability |
| `run_action_list,name=aoe` | runs `aoe`; the actions after this one do not run |
| `call_action_list,name=aoe` | runs `aoe`, then the next action when nothing in it is cast |
| `switch_target,target_if=<pick>` | sets the hero's target from here on, and casts nothing |
| `variable,name=<name>,op=<op>,value=<value>` | changes `variable.<name>`; `op` is `set` (the default), `add`, `sub` or `reset` |

Options of an ability action:

- `use_off_gcd=1`: a candidate while the global cooldown runs (Ardeos's `incinerate,use_off_gcd=1`). An auto attack needs
  no such option.
- `use_while_casting=1`: a candidate while a cast or a channel runs (Rime's `ice_blitz,use_while_casting=1`)
- `interrupt_if=<condition>`: stops the action's own channel after a tick, once the global cooldown has ended, when the
  condition is true and an action above the line is ready. It reads `ticks`, `after_sec` and `after_pct` of the channel.
- `interrupt_immediate=1`: with `interrupt_if`, stops the channel with no wait for a tick or the global cooldown

## Targets

The hero keeps one target until it dies, and then has the first enemy in combat. `target_if` picks another for the cast,
and the action's `target.*` and `debuff.*` read the pick:

- `target_if=min:debuff.<name>.remains`: the enemy with the lowest value (`max:` for the highest)
- `target_if=debuff.<name>.down`: the first enemy where it is true; the action is skipped when there is none

An ability with a party member target (Xavian's Brilliant Flare) picks a member, and its conditions read `member.*`:

- `target_if=min:member.health.pct`: the living member with the lowest health, the hero included
- `target_if=member.role.tank`: the first living member where it is true
- no `target_if`: the hero

`target_ally=1` makes an ability that damages an enemy or heals an ally (Twilight Skybolt) heal a member. An ability for a
dead member has the dead members as its candidates.

## Values

[Fight values in action lists](SIMULATING.md#fight-values-in-action-lists) has the values of dungeons, bosses and targets.

| Value | Meaning |
| --- | --- |
| `prev.<ability>`, `prev_gcd.<ability>` | 1 when the last cast started, or the last on the global cooldown, is that ability |
| `channel.<ability>.ticks`, `.after_sec`, `.after_pct` | a running channel's ticks, seconds and percent gone |
| `debuff.<name>.oldest.remains`, `.newest.remains` | the first or last application of a debuff whose applications run on their own |
| `min:debuff.<name>.remains`, `max:debuff.<name>.remains` | the shortest or longest on any enemy in combat; with none, `min:` is very large and `max:` is 0 |
| `health`, `health.max`, `health.pct`, `health.deficit`, `absorb` | the hero's |
| `incoming_damage_<n>s` | the health the hero lost to hits in the last n seconds; `.pct` is in percent of max health |
| `incoming_hits_<n>s` | the same before absorbs |
| `incoming_hit.<name>.in` | seconds to the next hit of the damage pattern's lines of that name, from 1.5 s before it; 10000 until then ([names](SIMULATING.md#the-default-list)) |
| `party.size`, `party.alive`, `party.dead` | the party's members, the hero included |
| `party.health.pct.min`, `party.health.pct.avg`, `party.deficit` | the living members' health |
| `party.below.<n>` | the living members under n% health |
| `tank.health.pct`, `healer.health.pct` | the first living member of the role; 100 with none |
| `tank.incoming_damage_<n>s`, `tank.incoming_hits_<n>s` | the tank's, with `.pct`; 0 with none |
| `member.health.pct`, `member.health.deficit`, `member.absorb` | the picked member's |
| `member.role.tank`, `.healer`, `.dps`, `member.is_hero` | 1 or 0 |
| `member.buff.<aura>.up`, `member.buff.<aura>.remains` | an aura on the member |
| `member.incoming_damage_<n>s`, `member.incoming_hits_<n>s` | the member's, with `.pct` |

## Relic powers

Every hero casts the relic powers by name. All but `revive` are castable during the global cooldown.

| Power | Effect | Cooldown |
| --- | --- | --- |
| `rejuvenate` | heals the hero for 40% of its max health | 120 s |
| `obsidian_skin` | the hero takes 30% reduced damage for 9 s | 60 s |
| `sanctuary` | each living member takes 15% reduced damage for 15 s | 180 s |
| `revive` | brings a dead member back at 40% of its max health after a 2 s cast. A healer's sim heals each lethal hit, so no member stays dead | 300 s |

## Debug an action list

The **APL Debugger** fights one fight and keeps every decision: the action lines read in order, each with its outcome,
its condition's values, and the state of the hero, enemies and party before the cast.

- **Replay in debugger** on a sim result fights the sim's typical fight again.
- **Debug** in the APL Editor runs the list as it is in the editor, unsaved edits included, with a build, fight and seed
  you pick.
