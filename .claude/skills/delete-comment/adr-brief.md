# Decision record brief

SimFell (the repository your prompt names) is deleting every code comment. A classifier marked some
comments as decision records: each gives a non-obvious reason the code is as it is. You move the decision records of
one group out of the code's comments and into prose, so nothing a maintainer needs is lost when the comments go.

`<s>` is the scratchpad folder your prompt names.

## Limits

- Change no code file. The comments stay in the code; a tool deletes them later.
- Write only: ADR files under `docs/adr/`, your map file `<s>\adr-map\<group>.tsv`, and, for a `hero-<Hero>` group
  alone, that hero's `src/FellowshipSim.Core/Heroes/<Hero>/NOTES.md`.
- No commit, no push, no build, no test run, no `gh` call. Other agents write other ADR files at the same time; touch
  only files whose name starts with your group.

## Input

`<s>\decisions\<group>.tsv`, one row per comment: `id`, `file:line`, `note`. The note is a classifier's summary. The
comment itself is still in the code at `file:line`; read it and the code beside it whenever the note is thin, and
before you rely on any number, ID or log reference.

## A disposition for every row

Give each row exactly one disposition:

- `ADR`: the fact goes into an ADR you write. Target: the ADR's file name.
- `NOTES` (hero groups only): the fact is a game mechanic, a game value or its source (combat logs with their fights,
  tooltip text, a game data record) for the hero. The hero's `NOTES.md` is the record of those. When `NOTES.md` already
  states the fact with the same numbers and source, change nothing. Otherwise add it to the fitting section in the
  file's own style. A value no log has confirmed goes under the `## Unverified` heading. Target: the hero's name.
- `COVERED`: the repo already records the fact in prose or generated data, so a second copy would drift: a `docs/`
  page, `CLAUDE.md`, a `NOTES.md`, or the generated Codex class in `src/FellowshipSim.Core/Generated/Codex/` holding the
  value the comment quotes. Check that the place really has it. Target: the path.
- `T`: after reading the code, the comment restates what the names and code show. No target.
- `S`: the comment is false today: the member, file or behaviour it names is gone or the code contradicts it. Target:
  what is gone, in a few words.
- `E`: the comment admits a shortcut a better implementation would replace (a hack, a guess, a TODO, an approximation).
  Target: one or two self-contained sentences naming the type or member, the shortcut, and what a correct
  implementation does.

In a hero group, a code-structure decision (why the hero's code is built a certain way) is `ADR`; a fact about the
game is `NOTES`. In every other group a decision is `ADR`.

## ADRs

File name: `docs/adr/<group>--<slug>.md`, slug in lowercase kebab case, two hyphens after the group exactly as given.
One ADR covers one topic: a type, a mechanic, or one behaviour of a subsystem. Gather every row about the topic into
it, usually 5 to 15 rows. Each ADR keeps every number, ID, address, log reference and source its rows give. Layout:

```
# <Title naming the decision>

Status: Accepted

## Context

<The facts behind the decision: the constraint, the log evidence, the measurement, the game rule.>

## Decision

<What the code does, naming its types and members. One paragraph or a list, one item per decision of the topic.>

## Code

- `path/File.cs`: `Type.Member`
```

Add `## Consequences` only when a row states one a maintainer must know. Write only positive assertions about the code
as it is: no section or sentence on alternatives, rejected options or things the code does not do. Follow the output
grammar rules in your CLAUDE.md for every sentence, use the project's own names for types and game entities, and use no
metaphor. Name code by path and member, never by line number, because the line numbers change when the comments go.

## Map file

`<s>\adr-map\<group>.tsv`, one line per input row, every id exactly once, tab-separated, no header:
`<id>	<disposition>	<target>`. No tab or newline inside a target.

## Final reply

One line: `<group>: files=<ADR files written> ADR=<n> NOTES=<n> COVERED=<n> T=<n> S=<n> E=<n> total=<n>`. The total
equals the input's row count; check it before replying.
