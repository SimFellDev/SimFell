# 0298. Test fixtures and skips name their logged fights

Status: Accepted

## Context

- The Vigour smoke tests' character fixture and `data/profiles/Vigour` are the character of report 1cAfr4DvZKzMqV76
  fight 10.
- The Xavian smoke tests' character fixture (`Fixtures/xavian_character.json`) and `data/profiles/Xavian` are the
  character of XyGpcHjNaAzgk7mW fight 20.
- p8VJDcBdxa7ghqG3 fight 121 has no character information for its Xavian, so it has no build to replay.
- The `dungeonstart` level of the Wyrmheart and Empyrean Sands runs is 82. Level 82 is no difficulty of the game's table.

## Decision

- `VIGOUR_CHARACTER_JSON` and `XAVIAN_CHARACTER_JSON` name a file for the imported character of each replayed fight, as
  JSON. The fixtures come from this output.
- `VIGOUR_PROFILE` and `XAVIAN_PROFILE` name a file for the imported character as a `.simc` profile, without the
  augmentations and glyphs `Catalog` lacks. The profiles under `data/profiles` come from this output.
- `VigourReplayTests.Vigour_Fights_Replay` and `XavianReplayTests.Xavian_Fights_Replay` write a line for a fight with no
  character information and go on to the next fight.
- `WholeFightTests.Each_Whole_Fight_File_Reads_Into_A_Dungeon_Text_DungeonProfile_Parses` expects
  `DungeonReader.FromFight` to throw `ArgumentException` for a file whose level has no difficulty, and lists the file
  under "No Eternal level".

## Code

- `tests/FellowshipSim.Tests/VigourReplayTests.cs`: `VigourReplayTests.Vigour_Fights_Replay`
- `tests/FellowshipSim.Tests/XavianReplayTests.cs`: `XavianReplayTests.Xavian_Fights_Replay`
- `tests/FellowshipSim.Tests/WholeFightTests.cs`: `WholeFightTests.Each_Whole_Fight_File_Reads_Into_A_Dungeon_Text_DungeonProfile_Parses`
