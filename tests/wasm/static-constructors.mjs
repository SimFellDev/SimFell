import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { extname, join, resolve, sep } from 'node:path';

const [build] = process.argv.slice(2);
if (!build) throw new Error('Usage: static-constructors.mjs <the build\'s folder, with wwwroot/_framework>');
const root = join(resolve(build), 'wwwroot');
const dotnetJs = readdirSync(join(root, '_framework')).find(f => /^dotnet(\.[a-z0-9]+)?\.js$/.test(f));

const browser = [
  process.env.CHROME_PATH,
  '/usr/bin/google-chrome',
  '/usr/bin/chromium',
  '/usr/bin/chromium-browser',
  '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
  `${process.env.PROGRAMFILES}\\Google\\Chrome\\Application\\chrome.exe`,
  `${process.env['PROGRAMFILES(X86)']}\\Google\\Chrome\\Application\\chrome.exe`,
  `${process.env['PROGRAMFILES(X86)']}\\Microsoft\\Edge\\Application\\msedge.exe`,
].find(path => path && existsSync(path));
if (!browser) throw new Error('No Chrome or Edge found. Set CHROME_PATH to one.');

const page = `<!DOCTYPE html><meta charset="utf-8"><script type="module">
  const report = body => fetch('/result', { method: 'POST', body: JSON.stringify(body) });
  try {
    const { dotnet } = await import('/_framework/${dotnetJs}');
    const runtime = await dotnet.create();
    const exports = (await runtime.getAssemblyExports('FellowshipSim.Web')).FellowshipSim.Web;
    await report({ debugLevel: runtime.getConfig().debugLevel, ...JSON.parse(exports.WorkerMeasures.StaticConstructors()) });
  } catch (e) {
    await report({ error: String(e?.stack ?? e) });
  }
</script>`;
const types = { '.js': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json' };

const result = await new Promise((done, fail) => {
  const server = createServer((request, response) => {
    const path = new URL(request.url, 'http://localhost').pathname;
    if (path === '/result') {
      let body = '';
      request.on('data', chunk => body += chunk).on('end', () => { response.end(); finish(() => done(JSON.parse(body))); });
      return;
    }
    const file = join(root, decodeURIComponent(path));
    if (path === '/') response.writeHead(200, { 'Content-Type': 'text/html' }).end(page);
    else if (file.startsWith(root + sep) && existsSync(file)) {
      response.writeHead(200, { 'Content-Type': types[extname(file)] ?? 'application/octet-stream' }).end(readFileSync(file));
    }
    else response.writeHead(404).end();
  });
  const profile = mkdtempSync(join(tmpdir(), 'simfell-chrome-'));
  let chrome;
  const timeout = setTimeout(() => finish(() => fail(new Error('No result from the browser in 3 minutes.'))), 180_000);
  function finish(then) {
    clearTimeout(timeout);
    chrome.once('exit', () => { rmSync(profile, { recursive: true, force: true, maxRetries: 10 }); then(); });
    chrome.kill();
    server.close();
  }
  server.listen(0, '127.0.0.1', () => {
    chrome = spawn(browser, ['--headless=new', '--no-sandbox', '--disable-gpu', '--no-first-run', `--user-data-dir=${profile}`,
      `http://127.0.0.1:${server.address().port}/`], { stdio: 'ignore' });
    chrome.once('error', fail);
  });
});

if (result.error) throw new Error(result.error);
const { debugLevel, assemblies, failures } = result;
console.log(`${result.types} types of ${assemblies.join(', ')} (debugLevel ${debugLevel})`);
if (!debugLevel) throw new Error('The runtime\'s debugging is off: the build is not a Debug build.');
for (const { type, error } of failures) console.error(`${type}: ${error}`);
if (failures.length) console.error(`Failed static constructors: ${failures.length}`);
process.exit(failures.length ? 1 : 0);
