import assert from "node:assert/strict";
import { beforeEach, test } from "node:test";
import { gzipSync } from "node:zlib";
import { loadHandler } from "./template-function.mjs";

const CLIENT_ID = "simfell-client";
const DAY_MS = 24 * 60 * 60 * 1000;

const failure = (status) => Object.assign(new Error(`S3 ${status}`), { $metadata: { httpStatusCode: status } });

let objects;
let writes;
let beforeWrite;
let users;
let userApiStatus;
let logs;
let handler;

class Command {
  constructor(input) {
    this.input = input;
  }
}
class GetObjectCommand extends Command {}
class PutObjectCommand extends Command {}
class DeleteObjectCommand extends Command {}

class S3Client {
  async send(command) {
    const { Key, Body, IfMatch, IfNoneMatch } = command.input;
    if (command instanceof GetObjectCommand) {
      const found = objects.get(Key);
      if (!found) throw failure(404);
      return { ETag: found.etag, Body: { transformToString: async () => found.body.toString() } };
    }
    if (command instanceof DeleteObjectCommand) {
      objects.delete(Key);
      return {};
    }
    await beforeWrite?.(Key);
    const current = objects.get(Key);
    if (IfNoneMatch && current) throw failure(412);
    if (IfMatch && !current) throw failure(404);
    if (IfMatch && current.etag !== IfMatch) throw failure(412);
    objects.set(Key, { body: Buffer.from(Body), etag: `etag-${++writes}`, input: command.input });
    return {};
  }
}

const load = () => loadHandler("Function", {
  modules: { "@aws-sdk/client-s3": { S3Client, GetObjectCommand, PutObjectCommand, DeleteObjectCommand } },
  env: { BUCKET: "bucket", CLIENT_ID, REPORTS_PER_USER: "3", FAVORITES_PER_USER: "2" },
  fetch: async (_url, { headers }) => {
    const user = users.get(headers.authorization.slice("Bearer ".length));
    const status = userApiStatus ?? (user ? 200 : 401);
    return new Response(JSON.stringify({ data: { userData: { currentUser: user ? { id: user } : null } } }), { status });
  },
  log: (line) => logs.push(line),
});

const tokenFor = (user, aud = CLIENT_ID) => {
  const token = `header.${Buffer.from(JSON.stringify({ aud })).toString("base64url")}.signature${user}`;
  users.set(token, user);
  return token;
};
const idOf = (number) => number.toString(16).padStart(32, "0");
const report = (title = "Rime sim") => ({ schema: 1, engineVersion: "1.0.0", summary: { title, meanDps: 100 }, sim: { profile: "rime" } });
const call = async (routeKey, token, { id, body, raw } = {}) => {
  const bytes = raw ?? (routeKey.startsWith("PUT") ? gzipSync(JSON.stringify(body)) : null);
  const response = await handler({
    routeKey,
    headers: token ? { authorization: `Bearer ${token}` } : {},
    pathParameters: id ? { id } : undefined,
    body: bytes ? bytes.toString("base64") : body && JSON.stringify(body),
    isBase64Encoded: bytes !== null,
  });
  return { status: response.statusCode, body: JSON.parse(response.body) };
};
const save = (token, number, body = report()) => call("PUT /reports/{id}", token, { id: idOf(number), body });
const list = async (token) => (await call("GET /me/reports", token)).body.reports;
const edit = (token, number, body) => call("PATCH /reports/{id}", token, { id: idOf(number), body });
const remove = (token, number) => call("DELETE /reports/{id}", token, { id: idOf(number) });
const hasReport = (number) => objects.has(`reports/${idOf(number)}.json`);
const age = (user, number, days) => {
  const entry = objects.get(`users/${user}/index.json`);
  const index = JSON.parse(entry.body);
  index.reports.find((r) => r.id === idOf(number)).savedAt = new Date(Date.now() - days * DAY_MS).toISOString();
  entry.body = Buffer.from(JSON.stringify(index));
};

beforeEach(() => {
  objects = new Map();
  users = new Map();
  logs = [];
  writes = 0;
  beforeWrite = undefined;
  userApiStatus = undefined;
  handler = load();
});

test("a saved report is gzipped JSON and in its user's list", async () => {
  const token = tokenFor(7);
  assert.equal((await save(token, 1)).status, 200);
  const { input } = objects.get(`reports/${idOf(1)}.json`);
  assert.equal(input.ContentEncoding, "gzip");
  assert.equal(input.ContentType, "application/json");
  const [entry] = await list(token);
  assert.equal(entry.id, idOf(1));
  assert.equal(entry.title, "Rime sim");
  assert.equal(entry.summary.meanDps, 100);
});

test("a request needs a token FellowshipLogs accepts, issued to SimFell", async () => {
  assert.equal((await save(null, 1)).status, 401);
  assert.equal((await save("not-a-jwt", 1)).status, 401);
  assert.equal((await save(tokenFor(7, "another-app"), 1)).status, 401);
  const refused = tokenFor(7);
  users.clear();
  assert.equal((await save(refused, 1)).status, 401);
  assert.equal(objects.size, 0);
});

test("a FellowshipLogs outage is a 503", async () => {
  userApiStatus = 500;
  assert.equal((await save(tokenFor(7), 1)).status, 503);
  assert.equal(objects.size, 0);
});

test("a retry of a user's own report succeeds and keeps the first", async () => {
  const token = tokenFor(7);
  await save(token, 1, report("First"));
  const first = objects.get(`reports/${idOf(1)}.json`).body;
  assert.equal((await save(token, 1, report("Second"))).status, 200);
  assert.equal(objects.get(`reports/${idOf(1)}.json`).body, first);
  assert.equal((await list(token)).length, 1);
});

test("a retry after a failed report write saves the report", async () => {
  const token = tokenFor(7);
  beforeWrite = (key) => {
    if (key.startsWith("reports/")) throw failure(500);
  };
  assert.equal((await save(token, 1)).status, 500);
  beforeWrite = undefined;
  assert.equal((await save(token, 1)).status, 200);
  assert.ok(hasReport(1));
});

test("another user's report ID is a conflict and stays theirs", async () => {
  const [owner, other] = [tokenFor(7), tokenFor(8)];
  await save(owner, 1);
  assert.equal((await save(other, 1)).status, 409);
  assert.deepEqual(await list(other), []);
  assert.equal((await remove(other, 1)).status, 404);
  assert.equal((await edit(other, 1, { title: "Mine" })).status, 404);
  assert.ok(hasReport(1));
});

test("a save past the limit deletes the oldest report and keeps favourites", async () => {
  const token = tokenFor(7);
  await save(token, 1);
  await edit(token, 1, { favorite: true });
  for (const number of [2, 3, 4, 5]) await save(token, number);
  assert.deepEqual((await list(token)).map((r) => r.id), [5, 4, 3, 1].map(idOf));
  assert.ok(hasReport(1));
  assert.ok(!hasReport(2));
});

test("favourites have a limit", async () => {
  const token = tokenFor(7);
  for (const number of [1, 2, 3]) await save(token, number);
  assert.equal((await edit(token, 1, { favorite: true })).status, 200);
  assert.equal((await edit(token, 2, { favorite: true })).status, 200);
  assert.equal((await edit(token, 3, { favorite: true })).status, 409);
});

test("a report leaves the list 90 days after its save, a favourite too", async () => {
  const token = tokenFor(7);
  await save(token, 1);
  await save(token, 2);
  await edit(token, 1, { favorite: true });
  age(7, 1, 91);
  age(7, 2, 89);
  assert.deepEqual((await list(token)).map((r) => r.id), [idOf(2)]);
});

test("an edit changes the list and leaves the report as saved", async () => {
  const token = tokenFor(7);
  await save(token, 1);
  const saved = objects.get(`reports/${idOf(1)}.json`);
  assert.equal((await edit(token, 1, { title: "Renamed" })).body.title, "Renamed");
  assert.equal((await list(token))[0].title, "Renamed");
  assert.equal(objects.get(`reports/${idOf(1)}.json`), saved);
  for (const body of [{}, { title: "" }, { title: 5 }, { favorite: "yes" }]) assert.equal((await edit(token, 1, body)).status, 400);
});

test("a delete removes the report and its entry", async () => {
  const token = tokenFor(7);
  await save(token, 1);
  assert.equal((await remove(token, 1)).status, 200);
  assert.ok(!hasReport(1));
  assert.deepEqual(await list(token), []);
});

test("two saves at once both reach the list", async () => {
  const token = tokenFor(7);
  await Promise.all([save(token, 1), save(token, 2)]);
  assert.deepEqual((await list(token)).map((r) => r.id).sort(), [idOf(1), idOf(2)]);
});

test("a malformed ID or report is a 400", async () => {
  const token = tokenFor(7);
  for (const id of ["../users/7/index", idOf(10).toUpperCase(), "abc"]) {
    assert.equal((await call("PUT /reports/{id}", token, { id, body: report() })).status, 400);
  }
  assert.equal((await call("PUT /reports/{id}", token, { id: idOf(1), raw: Buffer.from("plain") })).status, 400);
  assert.equal((await save(token, 1, { schema: 1 })).status, 400);
  assert.equal((await save(token, 1, report("x".repeat(301)))).status, 400);
  assert.equal(objects.size, 0);
});

test("a report over the size limit is a 413, gzipped or unpacked", async () => {
  const token = tokenFor(7);
  assert.equal((await call("PUT /reports/{id}", token, { id: idOf(1), raw: Buffer.alloc(4 * 1024 * 1024 + 1) })).status, 413);
  assert.equal((await call("PUT /reports/{id}", token, { id: idOf(1), raw: gzipSync(Buffer.alloc(33 * 1024 * 1024)) })).status, 413);
});

test("no log line or stored object has the token", async () => {
  const token = tokenFor(7);
  await save(token, 1);
  await list(token);
  userApiStatus = 500;
  await save(token, 2);
  assert.equal(logs.length, 3);
  assert.ok(logs.every((line) => !line.includes(token)));
  assert.ok([...objects.values()].every(({ body }) => !body.includes(token)));
});
