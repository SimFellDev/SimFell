import { spawn } from 'node:child_process';
import { createServer } from 'node:http';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { extname, join, resolve, sep } from 'node:path';

const [publish, requestFile, workersText = '8', cancelText = '0', resultFile] = process.argv.slice(2);
if (!requestFile) throw new Error('Usage: rank-browser.mjs <publish folder> <request file> [workers] [cancel after ms] [result file]');
const root = join(resolve(publish), 'wwwroot');
const chrome = process.env.CHROME ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const workers = Number(workersText);
const request = JSON.parse(readFileSync(requestFile, 'utf8'));
request.settings.degreeOfParallelism = workers;

const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.wasm': 'application/wasm' };
const server = createServer(async (incoming, answer) => {
  const path = join(root, decodeURIComponent(new URL(incoming.url, 'http://localhost').pathname));
  if (path !== root + sep && !path.startsWith(root + sep)) return answer.writeHead(403).end();
  const file = extname(path) ? path : join(root, 'index.html');
  try {
    const bytes = await readFile(file);
    answer.writeHead(200, { 'content-type': types[extname(file)] ?? 'application/octet-stream' }).end(bytes);
  } catch {
    answer.writeHead(404).end();
  }
});
await new Promise(done => server.listen(0, '127.0.0.1', done));
const address = `http://127.0.0.1:${server.address().port}/`;

const profile = mkdtempSync(join(tmpdir(), 'simfell-rank-'));
const browser = spawn(chrome, ['--headless=new', '--remote-debugging-port=0', `--user-data-dir=${profile}`, '--no-first-run', 'about:blank'],
  { stdio: ['ignore', 'ignore', 'pipe'] });
const closed = new Promise(done => browser.once('exit', done));
const endpoint = await new Promise((done, failed) => {
  let text = '';
  browser.stderr.on('data', part => {
    text += part;
    const line = text.match(/DevTools listening on (ws:\S+)/);
    if (line) done(line[1]);
  });
  browser.once('exit', () => failed(new Error(`Chrome stopped: ${text}`)));
});

const socket = new WebSocket(endpoint);
await new Promise(done => { socket.onopen = done; });
const waiting = new Map();
let nextId = 1;
socket.onmessage = ({ data }) => {
  const message = JSON.parse(data);
  if (message.method === 'Runtime.exceptionThrown') console.error(message.params.exceptionDetails.exception?.description);
  if (message.id == null) return;
  const { done, failed } = waiting.get(message.id);
  waiting.delete(message.id);
  if (message.error) failed(new Error(message.error.message));
  else done(message.result);
};
const send = (method, params = {}, sessionId) => new Promise((done, failed) => {
  const id = nextId++;
  waiting.set(id, { done, failed });
  socket.send(JSON.stringify({ id, method, params, sessionId }));
});

try {
  const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
  const { sessionId } = await send('Target.attachToTarget', { targetId, flatten: true });
  const page = (method, params) => send(method, params, sessionId);
  const evaluate = async expression => {
    const { result, exceptionDetails } = await page('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
    if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
    return result.value;
  };
  await page('Runtime.enable');
  await page('Page.enable');
  await page('Emulation.setHardwareConcurrencyOverride', { hardwareConcurrency: workers + 1 });
  await page('Page.navigate', { url: address });
  const measures = `(async () => {
    const until = performance.now() + 120000;
    while (performance.now() < until) {
      try {
        if (document.querySelector('#app > :not(.splash)')) {
          const exports = await globalThis.getDotnetRuntime(0).getAssemblyExports('FellowshipSim.Web');
          globalThis.rankMeasures = exports.FellowshipSim.Web.WorkerMeasures;
          return true;
        }
      } catch { }
      await new Promise(done => setTimeout(done, 200));
    }
    return false;
  })()`;
  if (!await evaluate(measures)) throw new Error('The app did not start in 120 s.');
  const rank = async (ranking, cancelAfterMs) =>
    JSON.parse(await evaluate(`rankMeasures.Rank(${JSON.stringify(JSON.stringify(ranking))}, ${cancelAfterMs})`));

  const warmUp = { ...request.options, stages: [{ targetError: 0, mostFights: 100, mostSurvivors: 1 }] };
  const started = await rank({ ...request, options: warmUp, candidates: request.candidates.slice(0, workers * 4) }, 0);
  console.log(`warm-up with the workers' start: ${started.seconds.toFixed(1)} s${started.error ? `, ${started.error}` : ''}`);
  const reply = await rank(request, Number(cancelText));
  if (reply.error) {
    console.log(`${reply.error}; ${reply.seconds.toFixed(1)} s in all, ${reply.secondsToCancel?.toFixed(2) ?? '-'} s after the cancel`);
  } else {
    const fights = reply.result.stages.reduce((sum, stage) => sum + stage.fights, 0);
    console.log(`${request.base.build.hero}, ${request.candidates.length} candidates, ${workers} workers: ${fights} fights in ${reply.seconds.toFixed(1)} s, ` +
      `${(fights / reply.seconds).toFixed(0)} fights/s, ${(request.candidates.length / reply.seconds).toFixed(1)} candidates/s`);
    for (const stage of reply.result.stages) console.log(`  ${JSON.stringify(stage)}`);
    if (resultFile) writeFileSync(resultFile, JSON.stringify(reply.result));
  }
} finally {
  await send('Browser.close').catch(() => { });
  await closed;
  server.close();
  rmSync(profile, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
