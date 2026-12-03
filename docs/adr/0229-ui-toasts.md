# 0229. Toasts redraw their own stack alone

Status: Accepted

## Context

`ToastProvider` wraps the content of each frame (`MainLayout`, `DesktopShell`). A redraw of the provider redraws the
frame's whole content, and an `EventCallback` redraws the component that gives it.

## Decision

- Components take `ToastProvider` as a cascading parameter:
  `[CascadingParameter] private ToastProvider Toasts { get; set; } = null!`. Several toasts show at once, newest last,
  and each closes with its X or after `ToastProvider.Duration` (6 seconds).
- `ToastProvider` redraws its `ToastStack` alone, so a toast does not redraw the frame's content.
- `ToastStack.OnClose` is an `Action`, because an `EventCallback` would redraw the provider and with it the frame's
  whole content.
- The toast stack is at `z-index` 90, over every layer but the tooltip, at the bottom centre of the window. The clicks
  between toasts reach the page.

## Code

- `src/FellowshipSim.UI/Shared/ToastProvider.razor`: `ToastProvider`, `ToastProvider.Duration`
- `src/FellowshipSim.UI/Shared/ToastStack.razor`: `ToastStack.OnClose`
- `src/FellowshipSim.UI/Shared/ToastStack.razor.css`
