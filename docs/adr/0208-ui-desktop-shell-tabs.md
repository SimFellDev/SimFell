# 0208. The desktop shell keeps every shown tab rendered

Status: Accepted

## Context

The desktop app has a tab per page, job and review page. A page's state lives in its rendered components. A sim's live
job and its saved result are the same sim, and after a restart a job tab has the saved sim alone.

## Decision

- `DesktopShell` and `DesktopTabs` keep each tab's content rendered once shown, so its state lasts while another tab is
  selected. Only the selected tab's content is visible.
- `DesktopTab.Key` is unique among the tabs: the page's type, the job's ID or the review page's file name. A job tab has
  the queue's `Job` or, after a restart, the `SavedSim` read back from the data folder.
- `DesktopTabs` gives a sim's live job and its saved result the same key (`JobKey` of the ID), so they share one tab.
- `FollowedReviews.TakeDone` returns true once per followed job. The job leaves the set, so a second Done notice opens
  nothing.
- `DesktopShell` is one column no wider than the window, so the result tabs scroll inside it instead of widening the
  page.
- `DesktopShell`'s `.bar` has `z-index` 30, above every page's own layers (sticky bars at 10, menus at 20 and 21). The
  results sidebar and the open list are in it.
- `DesktopShell`'s `.backdrop` covers the whole window, review iframes included, so a click outside the open list closes
  it.

## Code

- `src/FellowshipSim.UI/Shell/DesktopShell.razor`: `DesktopShell`
- `src/FellowshipSim.UI/Shell/DesktopShell.razor.css`: `.bar`, `.backdrop`
- `src/FellowshipSim.UI/Shell/DesktopTab.cs`: `DesktopTab.Key`
- `src/FellowshipSim.UI/Shell/DesktopTabs.cs`: `DesktopTabs`, `DesktopTabs.JobKey`
- `src/FellowshipSim.UI/Shell/FollowedReviews.cs`: `FollowedReviews.TakeDone`
