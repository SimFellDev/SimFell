const modeKey = "apl-condition-mode";

export function attachDrag(root) {
  const onDragStart = (event) => {
    const grip = event.target instanceof Element ? event.target.closest("[data-grip]") : null;
    if (!grip || !root.contains(grip)) return;
    event.dataTransfer.effectAllowed = "move";
    const item = grip.closest("li");
    if (item) event.dataTransfer.setDragImage(item, 20, 20);
  };
  root.addEventListener("dragstart", onDragStart);
  return { dispose: () => root.removeEventListener("dragstart", onDragStart) };
}

export function readConditionMode() {
  try {
    return localStorage.getItem(modeKey) ?? "builder";
  } catch {
    return "builder";
  }
}

export function writeConditionMode(mode) {
  try {
    localStorage.setItem(modeKey, mode);
  } catch {
  }
}
