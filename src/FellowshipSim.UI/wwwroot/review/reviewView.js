let sheet = null;

async function styles() {
  if (sheet) return sheet;
  const css = await (await fetch('_content/FellowshipSim.UI/review/review.css')).text();
  sheet = new CSSStyleSheet();
  sheet.replaceSync(css);
  return sheet;
}

async function read(url, dotnet) {
  try {
    const response = await fetch(url, { credentials: 'same-origin' });
    if (response.ok) return await response.text();
  } catch {
  }
  return await dotnet.invokeMethodAsync('Read');
}

function runPageScript(page) {
  window.reviewRoot = page;
  for (const parsed of page.querySelectorAll('script:not([type])')) {
    const script = document.createElement('script');
    script.textContent = parsed.textContent;
    parsed.replaceWith(script);
  }
  delete window.reviewRoot;
}

export async function show(host, url, dotnet) {
  const root = host.shadowRoot ?? host.attachShadow({ mode: 'open' });
  host.reviewDotnet = dotnet;
  if (!host.reviewLinks) {
    host.reviewLinks = true;
    root.addEventListener('click', e => {
      const link = e.target.closest?.('a[href]');
      if (!link) return;
      const href = link.getAttribute('href');
      if (href.startsWith('#')) {
        e.preventDefault();
        root.getElementById(decodeURIComponent(href.slice(1)))?.scrollIntoView({ block: 'start' });
      } else if (/^[\w.-]+\.html$/.test(href)) {
        e.preventDefault();
        host.reviewDotnet.invokeMethodAsync('Open', href);
      }
    });
  }
  root.adoptedStyleSheets = [await styles()];
  root.innerHTML = '<p class="muted">Loading the review…</p>';
  const html = await read(url, dotnet);
  host.reviewHtml = html;
  const page = document.createElement('div');
  page.className = 'review';
  if (html) page.append(...new DOMParser().parseFromString(html, 'text/html').body.childNodes);
  else page.innerHTML = '<p class="muted">No review page.</p>';
  root.replaceChildren(page);
  runPageScript(page);
  return !!html;
}

export function save(host, fileName) {
  if (!host.reviewHtml) return;
  const link = document.createElement('a');
  link.href = URL.createObjectURL(new Blob([host.reviewHtml], { type: 'text/html' }));
  link.download = fileName;
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 0);
}

export function dispose(host) {
  host.reviewDotnet = null;
  host.reviewHtml = null;
}
