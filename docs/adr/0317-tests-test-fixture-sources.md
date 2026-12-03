# 0317. Test fixtures and expected values come from named logs, commits and references

Status: Accepted

## Context

- Report yMAZVJL9hTpFjqbC fight 7 (sww) has a Rime. Report fXyzwGcQkTrLD34R fight 4 (Stormwatch) has a Tariq.
- Report T2qLPpmMkrAtJ9B1 fight 18 has two Rising Spirit buffs with re-applications.
- Report mfcJd8T6Mvw4zQqB fight 37 has Lil Angst wearing Vexira's Venom (Mara) on legendary item 5900.
- A sim's enemies never fall to Executioner's Grin's health threshold. Without that legendary, Culling Strike has no cast
  in a sim.
- `main_sim_result.json` is a sim result of the CLI at main's commit bb7f56de. It has none of the `SimResult` members and
  summary keys (such as `Values`) added after that commit.
- Python's `hashlib` gives `base64url(sha256(verifier))`, unpadded, for the PKCE challenge.

## Decision

- `Fixtures/rime_character.json` is the Rime of yMAZVJL9hTpFjqbC fight 7, as the replay imported it.
  `RimeTalentSmokeTests.Run` reads it.
- `Fixtures/tariq_character.json` is the Tariq of fXyzwGcQkTrLD34R fight 4, as the replay imported it.
  `TariqTalentSmokeTests.Run` reads it. The talent sims have the Executioner's Grin legendary.
- `TariqReplayTests` writes the imported character as JSON to the file named by `TARIQ_CHARACTER_JSON`, the source of the
  smoke tests' fixture (fight 4's). It writes the character as a `.simc` profile to the file named by `TARIQ_PROFILE`,
  less the augmentations and glyphs `Catalog` lacks; `data/profiles/Tariq` is fight 4's.
- `RisingSpiritTests` has the re-application times of the two buffs of T2qLPpmMkrAtJ9B1 fight 18.
- `BuildEditorTests.A_Legendary_On_Its_Item_Is_Its_Option` has Vexira's Venom as item 5900 of mfcJd8T6Mvw4zQqB fight 37.
  `BuildCatalog.LegendaryOption` gives a worn item ID's legendary option.
- `FellowshipLogsSignInTests.The_Challenge_Is_The_Verifiers_SHA256_In_Base64url` has the challenge Python's `hashlib`
  gives for the verifier.
- `SimEngineContractTests.A_Saved_Result_Of_Main_Opens_With_Each_New_Member_Null` and
  `SavedSimSummaryTests.A_Result_Of_Main_Has_Its_DPS_Alone` read `Fixtures/main_sim_result.json`, each newer member null.
  `SavedSimSummaryTests` writes a summary file of main with none of the new keys, and `SimResultLibrary` reads it with
  those keys null.
- With `WP12_SAVE_DIR` set, `SavedSimSummaryTests.A_Scripted_Fights_Result_Has_The_Values_Its_Page_Shows` writes the
  scripted healer's result JSON to `scripted-healer.result.json` in that folder, for the result page's screenshots.

## Code

- `tests/FellowshipSim.Tests/RimeTalentSmokeTests.cs`: `RimeTalentSmokeTests.Run`
- `tests/FellowshipSim.Tests/TariqTalentSmokeTests.cs`: `TariqTalentSmokeTests`, `TariqTalentSmokeTests.Run`
- `tests/FellowshipSim.Tests/TariqReplayTests.cs`: `TariqReplayTests`
- `tests/FellowshipSim.Tests/RisingSpiritTests.cs`: `RisingSpiritTests`
- `tests/FellowshipSim.Tests/Services/BuildEditorTests.cs`: `BuildEditorTests.A_Legendary_On_Its_Item_Is_Its_Option`
- `tests/FellowshipSim.Tests/Services/FellowshipLogsSignInTests.cs`:
  `FellowshipLogsSignInTests.The_Challenge_Is_The_Verifiers_SHA256_In_Base64url`
- `tests/FellowshipSim.Tests/SimEngineContractTests.cs`:
  `SimEngineContractTests.A_Saved_Result_Of_Main_Opens_With_Each_New_Member_Null`
- `tests/FellowshipSim.Tests/Services/SavedSimSummaryTests.cs`: `SavedSimSummaryTests.A_Result_Of_Main_Has_Its_DPS_Alone`,
  `SavedSimSummaryTests.A_Saved_Sims_Summary_File_Keeps_The_Values_And_Reads_Back_Without_Them_From_Main`,
  `SavedSimSummaryTests.A_Scripted_Fights_Result_Has_The_Values_Its_Page_Shows`
