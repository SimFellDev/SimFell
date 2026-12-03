# Comment classification brief

You classify every comment block in one shard file of the SimFell repo (the repository your prompt names).
Every comment will be deleted from the code afterwards. Your classification decides whether its content is thrown
away, becomes a GitHub issue, or is moved into an ADR. You change no file in the repository. You write one output file.

## Input

Your shard is `<s>\extract\<shard>.txt`, where `<s>` is
the scratchpad folder your prompt names.
Read all of it (use `offset` and `limit` on the Read tool for a long file). Each entry is:

```
### <6-digit id> <path>:<line> <kind>
<comment text>
--- code
<the code the comment is attached to>
```

## Categories

Give each block exactly one category.

- `T` Tautology. The comment says what the names, types and code beside it already say: what a member is, what a
  parameter is, what the next lines do, a section label, a restated signature. A doc comment describing a member whose
  name and code show the same thing is `T`.
- `S` Stale. The comment names code, a member, a file, a behaviour or a value that no longer exists or that the code
  beside it contradicts. Commented-out code is `S`. A finished TODO is `S`. When a comment names an identifier you
  cannot see in the entry's code, Grep the repo for it before choosing `S`.
- `E` Excuse. The comment admits or permits a shortcut in the implementation: a hack, a workaround, a TODO or FIXME
  for missing work, "for now", "temporary", "approximation", "good enough", "simplified", a hardcoded special case, a
  swallowed exception, a fudge value, a guess, a value marked `UNVERIFIED`, a known wrong result left in place.
- `D` Decision Record. The comment gives a non-obvious reason the code is as it is, a fact a reader cannot get from
  the code: the source of a value or mechanic (combat logs, tooltip text, a game data record, a measurement), a
  constraint of a platform, runtime or library, a required order, a measured performance result, a rule of the game the
  code follows.
- `F` Functional. The comment is a directive a tool reads (the extractor should have left these out; flag any you
  find).

Tests for the border cases:

- Delete the comment in your head. A reader with the code and the names loses nothing: `T`. A reader loses a fact:
  `D`, unless the fact is that the code is a shortcut (`E`) or the fact is false today (`S`).
- A comment with a reason and a restatement is `D`; keep only the reason in the note.
- A comment that explains a workaround forced by a real outside constraint (a browser limit, a runtime bug, a log
  format) is `D`. A comment that explains a shortcut the author chose and a better implementation exists is `E`.
- When unsure between `T` and `D`, open the file and read more of the code. Choose `D` only for a fact the wider code
  does not show.

## Output

Write `<s>\classified\<shard>.tsv` (same base name as the shard, extension `.tsv`), one line per block, every
id in the shard exactly once, tab-separated, no header:

```
<id>	<category>	<note>
```

- `T`: empty note.
- `S`: note of at most 12 words naming what is gone or contradicted.
- `E`: note of one or two sentences: the shortcut, and what a correct implementation does. Self-contained: name the
  type or member, because the reader of the note does not see the comment.
- `D`: note of one to three sentences stating the decision and its reason as plain facts, self-contained, naming the
  type or member and keeping every number, ID, log reference and source the comment gives. The note is the only copy
  of this fact after the comment is deleted, so lose nothing a maintainer needs.
- `F`: the directive's tool.

Notes have no tab and no newline. Write the file with the Write tool. For a large shard, write it in one Write call
after reading the whole shard.

## Final reply

One line only: `<shard>: T=<n> S=<n> E=<n> D=<n> F=<n> total=<n>`. The total must equal the number of `###` entries in
the shard. Check this before replying.
