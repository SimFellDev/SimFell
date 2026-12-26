const MaxWorkers = 16;

const workers = [];
const cancelled = new Set();
const rankings = new Map();
const bags = new Map();
let nextCall = 1;

export function cores() {
  return navigator.hardwareConcurrency || 2;
}

export function size() {
  return Math.max(1, Math.min(cores() - 1, MaxWorkers));
}

function spawn() {
  const url = new URL('./worker.js' + new URL(import.meta.url).search, import.meta.url);
  url.searchParams.set('dotnet', import.meta.resolve?.('../_framework/dotnet.js') ?? new URL('../_framework/dotnet.js', import.meta.url).href);
  const bundle = document.querySelector('meta[name="simfell-bundle"]')?.content;
  if (bundle) url.searchParams.set('bundle', new URL(bundle, document.baseURI).href);
  const worker = new Worker(url, { type: 'module' });
  const w = { worker, calls: new Map(), busy: 0, dead: false };
  w.ready = new Promise((resolve, reject) => { w.resolve = resolve; w.reject = reject; });
  w.ready.catch(() => { });
  worker.onmessage = ({ data }) => {
    if (data.type === 'ready') return w.resolve();
    if (data.type === 'bootError') return fail(w, new Error(data.message));
    const call = w.calls.get(data.id);
    if (!call) return;
    if (data.type === 'progress') return call.progress?.(data.text);
    w.calls.delete(data.id);
    if (data.error) call.reject(new Error(data.error));
    else call.resolve(data);
  };
  worker.onerror = e => fail(w, new Error(e.message || 'A sim worker stopped.'));
  return w;
}

function fail(w, error) {
  w.dead = true;
  w.reject(error);
  for (const call of w.calls.values()) call.reject(error);
  w.calls.clear();
  w.worker.terminate();
}

function ensure() {
  for (let i = workers.length - 1; i >= 0; i--) if (workers[i].dead) workers.splice(i, 1);
  while (workers.filter(w => !w.retiring).length < size()) workers.push(spawn());
}

function retire(w) {
  w.retiring = true;
  release(w);
}

function release(w) {
  w.busy--;
  if (w.retiring && w.busy === 0 && !w.dead) {
    w.dead = true;
    w.worker.terminate();
  }
}

function call(w, message, progress) {
  return new Promise((resolve, reject) => {
    const id = nextCall++;
    w.calls.set(id, { resolve, reject, progress });
    w.worker.postMessage({ ...message, id });
  });
}

function leastBusy(count) {
  return workers.filter(w => !w.retiring).sort((a, b) => a.busy - b.busy).slice(0, count);
}

export async function simulate(runId, profileJson, settingsJson, chunkCount, wanted, sink) {
  ensure();
  const chosen = leastBusy(Math.max(1, Math.min(wanted ?? workers.length, workers.length, chunkCount)));
  await Promise.all(chosen.map(w => w.ready));
  const chunks = new Array(chunkCount);
  let next = 0;
  let resultChunks = chunkCount;
  try {
    await Promise.all(chosen.map(async w => {
      w.busy++;
      try {
        await call(w, { type: 'start', runId, profileJson, settingsJson });
        try {
          while (!cancelled.has(runId) && next < resultChunks) {
            const chunk = next++;
            const reply = await call(w, { type: 'chunk', runId, chunk });
            chunks[chunk] = reply.json;
            const answer = await sink.invokeMethodAsync('OnChunk', chunk, ...reply.moments);
            if (answer >= 0) resultChunks = Math.min(resultChunks, answer);
          }
        } finally {
          if (!w.dead) w.worker.postMessage({ id: 0, type: 'finish', runId });
        }
      } catch (e) {
        cancelled.add(runId);
        throw e;
      } finally {
        release(w);
      }
    }));
    const result = chunks.slice(0, resultChunks);
    if (cancelled.has(runId) || result.some(c => c === undefined)) throw new DOMException('The sim was cancelled.', 'AbortError');
    ensure();
    const w = chosen.find(c => !c.dead) ?? leastBusy(1)[0];
    await w.ready;
    w.busy++;
    try {
      return (await call(w, { type: 'combine', profileJson, settingsJson, chunks: result })).json;
    } finally {
      release(w);
    }
  } finally {
    cancelled.delete(runId);
  }
}

export function cancel(runId) {
  cancelled.add(runId);
}

export async function startRanking(runId, profileJson, settingsJson, optionsJson, wanted) {
  ensure();
  const chosen = leastBusy(Math.max(1, Math.min(wanted ?? workers.length, workers.length)));
  for (const w of chosen) w.busy++;
  rankings.set(runId, chosen);
  try {
    await Promise.all(chosen.map(async w => {
      await w.ready;
      await call(w, { type: 'startRanking', runId, profileJson, settingsJson, optionsJson });
    }));
  } catch (e) {
    finishRanking(runId);
    throw e;
  }
  return chosen.length;
}

export async function rankBatch(runId, worker, batchJson) {
  const w = rankings.get(runId)[worker];
  if (w.dead) throw new Error('A sim worker stopped.');
  return (await call(w, { type: 'rankBatch', runId, batchJson })).json;
}

export function finishRanking(runId) {
  for (const w of rankings.get(runId) ?? []) {
    if (!w.dead) w.worker.postMessage({ id: 0, type: 'finishRanking', runId });
    release(w);
  }
  rankings.delete(runId);
}

export async function bag(runId, type, json) {
  const w = spawn();
  bags.set(runId, w);
  try {
    await w.ready;
    return (await call(w, { type, json })).json;
  } finally {
    bags.delete(runId);
    if (!w.dead) fail(w, new Error('The bag is done.'));
  }
}

export function cancelBag(runId) {
  const w = bags.get(runId);
  if (w) fail(w, new DOMException('The bag was cancelled.', 'AbortError'));
}

export async function reviewFight(reportCode, fightId, playerId, accessToken, clientId, clientSecret, sink) {
  ensure();
  const [w] = leastBusy(1);
  await w.ready;
  w.busy++;
  try {
    return (await call(w, { type: 'reviewFight', reportCode, fightId, playerId, accessToken, clientId, clientSecret },
      text => sink.invokeMethodAsync('OnProgress', text))).bytes;
  } finally {
    retire(w);
  }
}

export async function importPartyFight(reportCode, fightId, playerId, accessToken, clientId, clientSecret, profileJson, settingsJson, sink) {
  ensure();
  const [w] = leastBusy(1);
  await w.ready;
  w.busy++;
  try {
    return (await call(w, { type: 'importPartyFight', reportCode, fightId, playerId, accessToken, clientId, clientSecret, profileJson, settingsJson },
      text => sink.invokeMethodAsync('OnProgress', text))).json;
  } finally {
    retire(w);
  }
}

export async function traceFight(profileJson, settingsJson) {
  ensure();
  const [w] = leastBusy(1);
  await w.ready;
  w.busy++;
  try {
    return (await call(w, { type: 'traceFight', profileJson, settingsJson })).json;
  } finally {
    release(w);
  }
}

export async function review(rawFight, playerId, sink) {
  ensure();
  const [w] = leastBusy(1);
  await w.ready;
  w.busy++;
  try {
    return (await call(w, { type: 'review', rawFight, playerId }, text => sink.invokeMethodAsync('OnProgress', text))).bytes;
  } finally {
    retire(w);
  }
}

export async function importFight(wholeFight, playerId, profileJson, settingsJson) {
  ensure();
  const [w] = leastBusy(1);
  await w.ready;
  w.busy++;
  try {
    return (await call(w, { type: 'importFight', wholeFight, playerId, profileJson, settingsJson })).json;
  } finally {
    retire(w);
  }
}
