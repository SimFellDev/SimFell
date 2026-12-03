---
name: delete-comment
description: Use when asked to delete code comments, to lower the comment baseline, or when invoked as /delete-comment [<path>...]. Classifies every remaining comment as tautology, stale, excuse or decision record, moves each decision record into an ADR or a hero's NOTES.md, files an issue for each excuse, deletes the comments with tools/comments.cs and lowers tools/comment-baseline.tsv.
argument-hint: "[<path>...]"
---

# Delete comment: classify, record, delete, lower the baseline

Code in this repository has no comments. `tools/comments.cs` finds, extracts and deletes them, and its `check` command
is the CI lint: a file fails when its comment lines exceed its count in `tools/comment-baseline.tsv`. This skill deletes
the comments the baseline still allows. With paths as arguments it works those files and folders alone; with none it
works every file in the baseline.

The session orchestrates and keeps its own context small: agents read the comments, and each agent reads its brief
from this folder. `<s>` below is the session's scratchpad folder. Give every agent `<s>` and the repository's path in
its prompt, because the briefs name both as placeholders.

## 1. Measure

```
dotnet run tools/comments.cs -- count
dotnet run tools/comments.cs -- extract --out <s>/extract
```

`extract` writes `index.tsv` (one row per comment block: id, file, lines, kind, span, hash), `shards.tsv` and one
shard file per area with each block's text and the code it is attached to. Files under `Generated/` are generator
output and stay out of `extract` and `strip`. With path arguments, classify only the shards with blocks under those paths.

## 2. Classify

One Sonnet agent per shard, all at once, each with [classify-brief.md](classify-brief.md). Each writes
`<s>/classified/<shard>.tsv`: `id`, category, note. The categories:

| Category | Meaning | Action |
|---|---|---|
| `T` Tautology | Restates what the names, types and code show | Delete |
| `S` Stale | Names code or behaviour the code no longer has | Delete |
| `E` Excuse | Admits a shortcut in the implementation | Delete, and file an issue for the fix |
| `D` Decision Record | A non-obvious reason the code is as it is | Move into an ADR or `NOTES.md`, then delete |

Join the classified files with `index.tsv` and check every id has exactly one row with a valid category before going
on. Have one agent of the session's own model audit a 1-in-25 sample of the `T` rows for facts a reader cannot recover
from the code; reclassify what it finds, and its pattern across the rest of the class.

## 3. Decision records

Group the `D` rows by area, at most 100 rows a group and a file's rows together. A row whose path names a hero belongs
to that hero's group (`hero-<Hero>`, hero names from `src/FellowshipSim.Core/Heroes`), tests included, so one agent
alone edits each hero's `NOTES.md`. Write each group's rows to `<s>/decisions/<group>.tsv` (`id`, `file:line`, note).

One Opus agent per group with [adr-brief.md](adr-brief.md). Each row gets a disposition in `<s>/adr-map/<group>.tsv`:

- `ADR`: a new `docs/adr/<group>--<slug>.md`.
- `NOTES`: a game mechanic or value of a hero, in `Heroes/<Hero>/NOTES.md`.
- `COVERED`: a `docs/` page, `CLAUDE.md`, a `NOTES.md` or a generated Codex class already has the fact.
- `T`, `S`, `E`: the classification changed after the agent read the code. `E` rows join step 4.

Then number the new ADRs: rename each `docs/adr/<group>--<slug>.md` to `docs/adr/NNNN-<area>-<slug>.md`, the area
being the group without its chunk number (`engine-replay`, `hero-rime`), continuing from the highest number in
`docs/adr/`. Set its first line to `# NNNN. <Title>`, add its line to `docs/adr/README.md` under its area's heading,
and give every reference to the old file name the new one.

## 4. Excuses

Group the `E` rows the same way into `<s>/excuses/<group>.tsv`. One Opus agent per group with
[issue-brief.md](issue-brief.md). Each checks its rows against the code and writes one draft per shortcut,
`<s>/issues/<group>--<slug>.md`, and a disposition per row in `<s>/issue-map/<group>.tsv`. A `D` row from this step
goes back through step 3.

File each draft, one `gh` call at a time, and keep the issue numbers:

```
gh issue create --repo SimFellDev/SimFell --title "<title>" --body-file <draft body>
```

## 5. Delete

Every block with a final disposition is deleted: write their ids, one per line, to `<s>/ids.txt`.

```
dotnet run tools/comments.cs -- strip --index <s>/extract/index.tsv --ids <s>/ids.txt
dotnet build -c Release
dotnet test -c Release
```

`strip` checks each comment's hash and each C# file's token stream, so a file changed since `extract` stops the run;
extract again in that case. Git history has every deleted comment.

## 6. Lower the baseline

```
dotnet run tools/comments.cs -- check --update
dotnet run tools/comments.cs -- check
```

`check --update` lowers or removes baseline entries and never raises one. Commit the code, the ADRs, the `NOTES.md`
changes and the baseline together. The pull request's body gives the comment lines deleted, the baseline's remaining
total, the ADRs added and the issues filed.
