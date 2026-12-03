const bound = new WeakSet();

export function open(dialog) {
  if (!bound.has(dialog)) {
    bound.add(dialog);
    dialog.addEventListener("click", (event) => {
      if (event.target === dialog) dialog.close();
    });
  }
  dialog.showModal();
  dialog.querySelector(".body")?.scrollTo(0, 0);
}
