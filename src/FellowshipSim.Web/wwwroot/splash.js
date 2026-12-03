(function () {
  'use strict';

  const FreshKey = 'simfell-fresh-start';

  const fresh = sessionStorage.getItem(FreshKey) != null;
  sessionStorage.removeItem(FreshKey);

  const bundleAddress = document.querySelector('meta[name="simfell-bundle"]')?.content || null;

  const element = id => document.getElementById(id);

  const loading = () => document.querySelector('#app > .splash') != null;

  function setStatus(text) {
    const status = element('splash-status');
    if (status) status.textContent = text;
  }

  function setProgress(loaded, total) {
    if (total) document.documentElement.style.setProperty('--splash-progress', `${Math.min(100, loaded / total * 100)}%`);
  }

  function explain(problem) {
    if (problem.kind === 'status' && problem.answer.code === 404) {
      return { title: 'SimFell update', text: 'A new version is available.', action: 'update' };
    }
    return {
      title: 'SimFell did not load',
      text: 'An error occurred during loading. Try again shortly.',
      action: problem.kind === 'damaged' ? 'reset' : 'reload',
    };
  }

  function detail(problem) {
    return [
      problem.address ? new URL(problem.address, document.baseURI).href : null,
      problem.answer?.status,
      ...(problem.answer?.headers ?? []),
      ...(problem.detail ?? []),
      String(problem.message ?? problem),
    ].filter(line => line).join('\n');
  }

  async function scriptProblem(address, message) {
    try {
      const response = await fetch(address, { cache: 'no-store' });
      const answer = { code: response.status, status: `${response.status} ${response.statusText}`.trim(), headers: [] };
      return { kind: response.ok ? null : 'status', address, answer, message };
    } catch {
      return { kind: 'unreachable', address, message };
    }
  }

  function onStartError(error) {
    if (loading() && element('splash-error').hidden) showError(error ?? 'An error with no text.');
  }

  function showError(problem) {
    console.error(problem);
    const { title, text, action } = explain(problem);
    setStatus(text);
    element('splash-error-title').textContent = title;
    element('splash-error-text').textContent = text;
    element('splash-error-detail').textContent = detail(problem);
    const reset = element('splash-reset');
    const reload = element('splash-reload');
    reset.textContent = action === 'update' ? 'Install update' : 'Reset cache';
    reload.hidden = action === 'update';
    const [suggested, other] = action === 'reload' ? [reload, reset] : [reset, reload];
    suggested.classList.remove('secondary-button');
    other.classList.add('secondary-button');
    suggested.parentElement.append(other, suggested);
    element('splash-error').hidden = false;
    suggested.focus();
    new MutationObserver((_, observer) => {
      if (loading()) return;
      element('splash-error').hidden = true;
      observer.disconnect();
    }).observe(element('app'), { childList: true });
  }

  async function resetCache() {
    for (const button of [element('splash-reset'), element('splash-reload')]) button.disabled = true;
    element('splash-reset').textContent = 'Downloading…';
    const reload = url => fetch(url, { cache: 'reload' });
    try {
      const addresses = new Set([new URL('bundle.js', document.baseURI).href]);
      for (const page of new Set([location.href, document.baseURI])) {
        const response = await reload(page);
        const html = new DOMParser().parseFromString(await response.text(), 'text/html');
        const named = [
          ...[...html.querySelectorAll('link[rel~="stylesheet"][href]')].map(link => link.getAttribute('href')),
          ...[...html.querySelectorAll('script[src]')].map(script => script.getAttribute('src')),
          ...Object.values(importsOf(html)),
        ];
        for (const address of named) {
          const url = new URL(address, document.baseURI);
          if (url.origin === location.origin) addresses.add(url.href);
        }
      }
      await Promise.allSettled([...addresses].map(reload));
    } catch (e) {
      console.error('Reset cache', e);
    }
    sessionStorage.setItem(FreshKey, '1');
    location.reload();
  }

  function importsOf(html) {
    try {
      return JSON.parse(html.querySelector('script[type="importmap"]')?.textContent || '{}').imports ?? {};
    } catch {
      return {};
    }
  }

  async function loadFiles() {
    setStatus('Downloading SimFell…');
    let module;
    try {
      module = await import('./bundle.js');
    } catch (e) {
      throw await scriptProblem('bundle.js', String(e?.message ?? e));
    }
    const files = await module.loadBundle(new URL(bundleAddress, document.baseURI).href,
      { cache: fresh ? 'reload' : 'force-cache', verify: true, progress: setProgress });
    return { files, loadBootResource: module.resourceLoader(files) };
  }

  async function start() {
    element('splash-reset').addEventListener('click', resetCache);
    element('splash-reload').addEventListener('click', () => location.reload());
    if (typeof window.Blazor?.start !== 'function') {
      const address = element('blazor-script')?.getAttribute('src') ?? '_framework/blazor.webassembly.js';
      showError(await scriptProblem(address, 'The Blazor script did not load.'));
      return;
    }
    try {
      const bundle = bundleAddress ? await loadFiles() : null;
      setStatus(bundle ? 'Starting…' : 'Loading SimFell…');
      window.addEventListener('unhandledrejection', event => onStartError(event.reason));
      window.addEventListener('error', event => onStartError(event.error ?? event.message));
      await window.Blazor.start(bundle ? { loadBootResource: bundle.loadBootResource } : {});
      bundle?.files.clear();
    } catch (e) {
      showError(e);
    }
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start, { once: true });
  else start();
})();
