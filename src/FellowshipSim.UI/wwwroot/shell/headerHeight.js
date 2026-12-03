const phone = window.matchMedia("(max-width: 600px)");

export function observe(header) {
  const root = document.documentElement;
  let tucked = false;
  let lastY = window.scrollY;

  const update = () => {
    header.style.top = tucked ? `-${header.offsetHeight}px` : "";
    root.style.setProperty("--header-height", tucked ? "0px" : `${header.offsetHeight}px`);
  };

  const scrolled = () => {
    const y = window.scrollY;
    const tuck = phone.matches && y > header.offsetHeight && (y > lastY + 4 || (tucked && y >= lastY - 4));
    if (Math.abs(y - lastY) > 4 || y <= header.offsetHeight) lastY = y;
    if (tuck !== tucked) {
      tucked = tuck;
      update();
    }
  };

  const resized = new ResizeObserver(update);
  resized.observe(header);
  window.addEventListener("scroll", scrolled, { passive: true });
  phone.addEventListener("change", scrolled);
  update();
  return {
    dispose() {
      resized.disconnect();
      window.removeEventListener("scroll", scrolled);
      phone.removeEventListener("change", scrolled);
      header.style.top = "";
      root.style.removeProperty("--header-height");
    },
  };
}
