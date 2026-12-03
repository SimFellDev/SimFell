# 0233. The value pickers split work between the component and JavaScript

Status: Accepted

## Context

- A page's circuit can be gone when a component disposes its JS module, and the page's JavaScript listeners go with it.
- A page can close, or a picker's button element can leave the page, before the picker detaches.
- A sticky kind heading covers the top of the list.

## Decision

- `ValuePicker`'s open list is searchable. It shows every kind's names, then Number and Group, then each math function,
  then each prefix on a term. `valuePicker.js` filters the list and moves its selection; a pick runs in the component.
- `PropertyPicker`'s open list of the kind's properties has its selection moved by `valuePicker.js`, and a pick runs in
  the component. Each property has its path and meaning as its tooltip.
- `ValuePicker.Close` and `PropertyPicker.Close` are invoked from JavaScript with `focusButton` true on Escape and on a
  click outside every control, which returns focus to the button.
- `ValuePicker.Detach` and `PropertyPicker.Detach` swallow the JavaScript interop failure of a closed page or a button
  element gone from the page.
- `ValuePicker.DisposeAsync`, `PropertyPicker.DisposeAsync` and `ConditionReference.DisposeAsync` swallow
  `JSDisconnectedException`. The pickers also ignore the failure of a page already gone when they dispose their
  `DotNetObjectReference`.
- `ValuePicker` renders each kind as its own group. A kind heading is sticky inside its group, so the heading at the top
  names the kind of the names in view.
- `ValuePicker`'s options have `scroll-margin-top: 24px`, so an option scrolled into view clears the sticky kind heading.
- `ValuePicker`'s popup list has `max-height: min(60vh, 560px)`, about 20 rows on a 900px-high window.
- `ValuePicker.Placeholder` marks the picker of a group's empty row, which lists no prefixes.

## Code

- `src/FellowshipSim.UI/Apl/ValuePicker.razor`: `ValuePicker.Close`, `ValuePicker.Detach`, `ValuePicker.DisposeAsync`,
  `ValuePicker.Placeholder`
- `src/FellowshipSim.UI/Apl/ValuePicker.razor.css`: the popup list, the kind heading, the options
- `src/FellowshipSim.UI/Apl/PropertyPicker.razor`: `PropertyPicker.Close`, `PropertyPicker.Detach`,
  `PropertyPicker.DisposeAsync`
- `src/FellowshipSim.UI/Apl/ConditionReference.razor`: `ConditionReference.DisposeAsync`
