# 0224. The sim report's cast list: lines, column widths and virtualization

Status: Accepted

## Context

The cast list shows the typical fight as lines of text in a virtualized list. Virtualization needs a fixed row height,
and the rendered lines change as the list scrolls. An ability's hits may log under damage log IDs other than the
cast's. Hits of one name can come from two sources: Flight of the Navir's circling Frost Swallows (effect 1365) and the
Frost Swallows of Winter Orbs (ability 1033).

## Decision

- `SequenceRows` gives each cast every damage ID of the cast's name at the cast's moment.
- `SequenceRows` keeps hits of one name under two damage log IDs as two lines.
- An aura end within `FightEndSeconds` (0.05 s) of the fight's end is the fight ending, so it has no line.
- `SequenceColumnWidths` computes the column widths from every line, so a column keeps its width while the virtualized
  list renders other lines. Widths are in the cell's character widths: the clock; the 22-pixel icon, its 8-pixel margin
  and the name, plus the kind at 11 of the cell's 13 pixels after a 6-pixel margin, or the heading when longer; each
  hit's damage 10 pixels apart. Each cell has 20 pixels of padding. The table is as wide as its columns, or the card
  when that is wider.
- `HeadingCharWidth` is 1.1 cell character widths: a heading character is 11 pixels wide, capitals, 0.06em apart.
- `SequenceRowHeight` is 37 pixels: the 22-pixel icon plus the cell padding.
- Each line of `.cast-table td.hits` is one line high (`white-space: nowrap`) for the fixed row height.
- `SimJobResult` writes a space between hit amounts, so a copied line keeps the amounts apart. `.cast-table .hit + .hit`
  has a 6px margin, so with the space the amounts are about 10px apart.

## Code

- `src/FellowshipSim.UI/Jobs/SimJobResult.razor`: `SimJobResult.SequenceRows`, `SimJobResult.SequenceColumnWidths`,
  `SimJobResult.HeadingCharWidth`, `SimJobResult.SequenceRowHeight`, `SimJobResult.FightEndSeconds`
- `src/FellowshipSim.UI/Jobs/SimJobResult.razor.css`: `.cast-table td.hits`, `.cast-table .hit + .hit`
