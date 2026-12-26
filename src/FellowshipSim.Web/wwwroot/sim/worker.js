const params = new URL(import.meta.url).searchParams;
const { dotnet } = await import(params.get('dotnet') ?? '../_framework/dotnet.js');
const fights = await import(`./fights.js?v=${params.get('v') ?? ''}`);
const { loadBundle, resourceLoader } = await import(`../bundle.js?v=${params.get('v') ?? ''}`);

const began = performance.now();
let worker;

try {
  const files = params.get('bundle') ? await loadBundle(params.get('bundle'), { cache: 'force-cache' }) : null;
  const runtime = await (files ? dotnet.withResourceLoader(resourceLoader(files)) : dotnet).create();
  files?.clear();
  runtime.setModuleImports('simWorker', {
    progress: (id, text) => postMessage({ id, type: 'progress', text }),
    bytes: bytes => bytes,
    saveFight: (reportCode, fightId, playerId, view) => {
      const text = view.slice();
      view.dispose();
      return fights.save(fights.key(reportCode, fightId, playerId), text);
    },
    savePartyFight: (fightKey, view) => {
      const text = view.slice();
      view.dispose();
      return fights.save(fightKey, text);
    },
  });
  const exports = await runtime.getAssemblyExports('FellowshipSim.Web');
  worker = exports.FellowshipSim.Web.SimWorker;
  postMessage({ type: 'ready', bootMs: performance.now() - began });
} catch (e) {
  postMessage({ type: 'bootError', message: String(e?.message ?? e) });
}

onmessage = async ({ data }) => {
  const reply = { id: data.id };
  const started = performance.now();
  try {
    switch (data.type) {
      case 'start': worker.Start(data.runId, data.profileJson, data.settingsJson); break;
      case 'chunk': {
        reply.json = worker.Chunk(data.runId, data.chunk);
        const { fights: { count, mean, m2 }, unmitigatedDamage, seconds } = JSON.parse(reply.json).errorMoments;
        reply.moments = [count, mean, m2, unmitigatedDamage, seconds];
        break;
      }
      case 'finish': worker.Finish(data.runId); return;
      case 'combine': reply.json = worker.Combine(data.profileJson, data.settingsJson, data.chunks); break;
      case 'startRanking': worker.StartRanking(data.runId, data.profileJson, data.settingsJson, data.optionsJson); break;
      case 'rankBatch': reply.json = worker.RankBatch(data.runId, data.batchJson); break;
      case 'enumerateBag': reply.json = worker.EnumerateBag(data.json); break;
      case 'sampleBag': reply.json = worker.SampleBag(data.json); break;
      case 'pickBag': reply.json = worker.PickBag(data.json); break;
      case 'finishRanking': worker.FinishRanking(data.runId); return;
      case 'traceFight': reply.json = await worker.TraceFight(data.profileJson, data.settingsJson); break;
      case 'review':
        worker.HoldFight(data.rawFight);
        reply.bytes = await worker.Review(data.playerId, data.id);
        break;
      case 'importFight':
        worker.HoldFight(data.wholeFight);
        reply.json = await worker.ImportFight(data.playerId, data.profileJson, data.settingsJson);
        break;
      case 'importPartyFight': {
        const kept = fights.bytes(await fights.read(fights.partyKey(data.reportCode, data.fightId)));
        if (kept != null) {
          postMessage({ id: data.id, type: 'progress', text: 'Using the fight saved in this browser' });
          worker.HoldFight(kept);
        }
        reply.json = kept != null
          ? await worker.ImportFight(data.playerId, data.profileJson, data.settingsJson)
          : await worker.ImportPartyFight(data.reportCode, data.fightId, data.playerId, data.accessToken, data.clientId,
            data.clientSecret, data.profileJson, data.settingsJson, data.id);
        break;
      }
      case 'reviewFight': {
        const kept = fights.bytes(await fights.read(fights.key(data.reportCode, data.fightId, data.playerId)));
        if (kept != null) {
          postMessage({ id: data.id, type: 'progress', text: 'Using the fight saved in this browser' });
          worker.HoldFight(kept);
        }
        reply.bytes = kept != null
          ? await worker.Review(data.playerId, data.id)
          : await worker.ReviewFight(data.reportCode, data.fightId, data.playerId, data.accessToken, data.clientId,
            data.clientSecret, data.id);
        break;
      }
      default: throw new Error(`No worker call named ${data.type}.`);
    }
  } catch (e) {
    reply.error = String(e?.message ?? e);
  }
  reply.ms = performance.now() - started;
  postMessage(reply, reply.bytes ? [reply.bytes.buffer] : []);
};
