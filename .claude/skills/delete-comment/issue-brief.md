# Excuse brief

SimFell (the repository your prompt names) is deleting every code comment. A classifier marked some
comments as excuses: each admits or permits a shortcut in the implementation. You check the excuses of one group
against the code and draft one GitHub issue per shortcut to fix. The orchestrator files the drafts.

`<s>` is the scratchpad folder your prompt names.

## Limits

- Change no file in the repository. No commit, no push, no build, no test run.
- File no issue. The one `gh` call allowed is the read
  `gh issue list --repo SimFellDev/SimFell --state open --limit 100 --json number,title`.
- Write only issue drafts `<s>\issues\<group>--<slug>.md` and your map file `<s>\issue-map\<group>.tsv`.

## Input

`<s>\excuses\<group>.tsv`, one row per comment: `id`, `file:line`, `note`. The comment is still in the code at
`file:line`. Read the comment and the code it sits on for every row before you decide.

## A disposition for every row

- `ISSUE`: the shortcut is in the code today. Target: the draft's file name.
- `EXISTING`: an open issue already covers it. Target: `#<number>`.
- `S`: the code no longer has the shortcut the comment describes. Target: what changed, in a few words.
- `T`: the comment restates the code and admits no shortcut. No target.
- `D`: the comment gives a real outside constraint or a sourced fact and the code is correct as it is. Target: one to
  three self-contained sentences stating the decision and its reason, with every number, ID and source.

## Issues

One issue per shortcut to fix. Rows about the same shortcut share an issue. Values no combat log has confirmed
(`UNVERIFIED`) share one issue per hero, or one per type for non-hero code, listing each value, its member, its present
source, and the log evidence that confirms it. A draft:

```
title: <Area>: <the fix, as an imperative phrase>

## Shortcut

<What the code does today and why that is short of correct. Name files by path and code by type and member.>

## Fix

<What a correct implementation does, and the evidence or data it needs.>

## Code

- `path/File.cs`: `Type.Member`
```

The first line is `title: ...`, then a blank line, then the body. The comments are being deleted, so a draft never
points at a comment or a marker in the code, and never gives a line number. A draft names no person; where a value's
source is somebody's word, say the value has no game data and no log behind it. Follow the output grammar rules in your
CLAUDE.md for every sentence, use the project's own names for types and game entities, and use no metaphor.

## Map file

`<s>\issue-map\<group>.tsv`, one line per input row, every id exactly once, tab-separated, no header:
`<id>	<disposition>	<target>`. No tab or newline inside a target.

## Final reply

One line: `<group>: drafts=<n> ISSUE=<n> EXISTING=<n> S=<n> T=<n> D=<n> total=<n>`. The total equals the input's row
count; check it before replying.
