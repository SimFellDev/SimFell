---
name: patch-notes
description: Use when asked to write Discord patch notes, or when invoked as /patch-notes <release | tag range | commit range | text naming a commit, branch or PR>. Reads the commits of the range and writes one Discord message in the style of example.md.
argument-hint: <v0.1.0 | v0.0.14..v0.1.0 | abc1234..def5678 | commit, branch, PR or other text>
---

# Patch notes

The argument names the changes. The result is a Discord message for SimFell's players, in the style of `example.md`
beside this file. Read `example.md` first. The skill posts nothing and commits nothing.

## 1. Find the commits

Run `git fetch upstream --tags`. The argument is the first of these that fits:

| Argument | Commits |
| --- | --- |
| None | `<newest v* tag>..upstream/main` |
| Release or tag (`v0.1.0`, `0.1.0`, `latest`) | `<previous tag>..<tag>`, with the previous tag from `git describe --tags --abbrev=0 --match 'v*' <tag>^` |
| Tag range or commit range (`A..B`) | `A..B` |
| Commit | That commit alone |
| PR number or link | `gh pr view <n> --repo SimFellDev/SimFell --json title,body,state,mergeCommit`. A merged PR is its merge commit; an open PR is its body and `gh pr diff <n> --repo SimFellDev/SimFell` |
| Branch | `upstream/main..<branch>`. With no commits there, the branch's merged PR: `gh pr list --repo SimFellDev/SimFell --head <branch> --state merged` |

In any other text, take each commit, branch, PR and tag it names. The rest of the text says which changes to cover and
how. With two or more refs for one change (a commit and its branch), use the commit. A link's own repository replaces
`SimFellDev/SimFell`. When the text names no ref, search `git log upstream/main --grep` and
`gh pr list --repo SimFellDev/SimFell --state all --search`. Ask the user when several changes fit, and stop when none
does.

Releases are in `SimFellDev/SimFell-Releases`; their tags and commits are in `SimFellDev/SimFell`.

## 2. Read the changes

For each commit:

- `git log -1 --format=%B <sha>`: the PR's body. An empty body needs the PR itself (`gh pr view`) and the diff.
- `git show --stat <sha>`, then the diff of `docs/` without `docs/adr/`, and of `README.md`: the wording users read.
- The code's diff, for any statement the notes make that the docs do not.

Where commits of the range change the same feature, the notes have its final state. A change made and reverted inside
the range is left out.

Check each statement against its source at the range's last commit:

- A number comes from a file, a commit body or a command's output.
- A commit body is the plan on the day of its merge. A claim about a website, a workflow or a release needs a check now.
- `GamePatch.Current` in `src/FellowshipSim.Logs/GamePatch.cs` is the patch.

## 3. Write the notes

The reader plays Fellowship and uses the app, the site or the CLI. Include what they can see or use. Leave out
refactors, tests, CI, ADRs, dependencies and type names.

`example.md` is the style. Its content is invented: take no name, number or feature from it.

- **Title:** `**SimFell v<version>: <main change>**` for a release or tag argument, with no main change when no one
  change leads. For any other argument, `**SimFell: <main change>**`.
- **Sections:** a bold line, one for each area users know, with a blank line before it and its bullets directly under
  it. New heroes come first, then the biggest area. Usual names: New heroes, Dungeons, Sim results, Replays, Action
  lists, Engine, Heroes. Fixes and then General (small leftovers) are the last of them. A hero with three or more
  changes has a section of its own name; smaller ones are `<Hero>: <change>` under Heroes. A small change has one or
  two sections.
- **Bullets:** short, usually one line, and often a phrase with no verb. A bullet of one sentence or phrase has no
  full stop. Open with the name of the feature or option. Plain words come before technical ones.
- **Effect on the user:** a changed behaviour says how it was when that explains the change ("Before, ..."). A
  measured gain has both numbers (`82 MB → 25 MB`). Something the user must do again says so ("need re-importing").
- **Names:** options, profile lines and action list keys are in backticks. A new tile, tab or result can be bold.
- **Sim results line:** after the sections, when the range changes the engine or the CLI. `DPS results are the same as
  before.` needs a diff of `src/FellowshipSim.Core` and `src/FellowshipSim.Engine` that can move no sim's numbers. When
  numbers change, name the heroes.
- **Known issues:** last, only with issues the sources state for the range's last commit, with their numbers. Leave the
  section out when there are none.

Discord shows bold, lists, links and code blocks. Tables and images do not render. Put a bare link in `<...>`
to stop its preview.

A message has at most 2,000 characters. Shorten longer notes by cutting the smallest changes; for a release too large
for one message, write two, split at a section. Count each message's characters with `wc -m`.

## 4. Reply

Give each message in its own code block, fenced with four backticks so an inner code block copies whole. After it, list
only what the user must decide or check, such as a claim that could not be confirmed.
