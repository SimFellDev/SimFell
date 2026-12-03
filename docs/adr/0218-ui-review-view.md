# 0218. A review page shows inside the app page in a shadow root

Status: Accepted

## Context

Each host serves the reviews folder its own way. The web app shares the review address's origin, and the desktop app's
review host is another origin. A script parsed by `DOMParser` never runs. A review page also opens as its own saved file.
A free-dice page and a review made before the findings file existed have no findings file.

## Decision

- `IReviewPages` gives the address of each review page in `ReplayLibrary.ReviewsDirectory`, and the host registers the
  implementation.
- `ReviewView` shows the review page inside the app page (`reviewView.js`), so the app page's scroll bar scrolls it.
  Findings JSON is read in .NET, so it works alike in the web, desktop and browser apps. Save keeps the review as its own
  HTML file.
- `ReviewView._hasFindings` is false for a free-dice page and for a review made before the findings file existed.
- `ReviewView.Read` returns the review page's file only when the visitor ran the review. The desktop app needs it
  because its review host is another origin.
- `reviewView.js` shows a review page in a shadow root styled by `review.css`, with the app's colours in place of the
  page's own stylesheet. A step link scrolls to its step, and a link to another review page opens it in the app. The
  page file is fetched from the review address when the app shares its origin (the web app), else read through .NET
  (the desktop app).
- `reviewView.js` `runPageScript` creates fresh script elements, because a script parsed by `DOMParser` never runs. The
  script reads its markup from `window.reviewRoot`, so its row toggles and engine states work as in the saved file.
- `review.css` is the review generator's stylesheet with the app's colours and fonts. The page's own stylesheet stays in
  the file for a saved page opened on its own.
- `ReviewsCard.PlaceClass` grades the log's place among the free-dice runs. Near 50% is a typical run, and near 0% or
  100% means the engine is off: `good` from 0.1 to 0.9, `warn` from 0.03 to 0.97, else `bad`.

## Code

- `src/FellowshipSim.UI/Services/IReviewPages.cs`: `IReviewPages`
- `src/FellowshipSim.UI/Shared/ReviewView.razor`: `ReviewView`, `ReviewView._hasFindings`, `ReviewView.Read`
- `src/FellowshipSim.UI/wwwroot/review/reviewView.js`: `runPageScript`
- `src/FellowshipSim.UI/wwwroot/review/review.css`
- `src/FellowshipSim.UI/Replay/ReviewsCard.razor`: `ReviewsCard.PlaceClass`
