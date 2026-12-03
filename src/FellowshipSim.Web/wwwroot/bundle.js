const ReportedHeaders = ['retry-after', 'age', 'x-cache', 'x-served-by', 'x-github-request-id', 'x-fastly-request-id',
  'etag', 'last-modified', 'content-length'];

export class BundleError extends Error {
  constructor(kind, message, address, answer, detail = []) {
    super(message);
    this.name = 'BundleError';
    this.kind = kind;
    this.address = address;
    this.answer = answer;
    this.detail = detail;
  }
}

export async function loadBundle(address, { cache = 'default', verify = false, progress } = {}) {
  let response;
  try {
    response = await fetch(address, { cache });
  } catch (e) {
    throw new BundleError('unreachable', String(e?.message ?? e), address, null);
  }
  const answer = {
    code: response.status,
    status: `${response.status} ${response.statusText}`.trim(),
    headers: ReportedHeaders.filter(h => response.headers.has(h)).map(h => `${h}: ${response.headers.get(h)}`),
  };
  if (!response.ok) throw new BundleError('status', `The server answered ${answer.status}.`, address, answer);

  let gzip = response.body;
  if (verify) {
    let bytes;
    try {
      bytes = await read(response, progress);
    } catch (e) {
      throw new BundleError('unreachable', String(e?.message ?? e), address, answer);
    }
    const named = /simfell\.([0-9a-f]{64})\.tar\.gz$/.exec(new URL(address, location.href).pathname)?.[1];
    if (named && crypto.subtle) {
      const hash = hex(await crypto.subtle.digest('SHA-256', bytes));
      if (hash !== named) {
        throw new BundleError('damaged', 'The download is not the named bundle.', address, answer,
          [`Named SHA-256: ${named}`, `Downloaded SHA-256: ${hash}`, `Downloaded bytes: ${bytes.length}`]);
      }
    }
    gzip = new Blob([bytes]).stream();
  }
  let files;
  try {
    files = await untar(gzip.pipeThrough(new DecompressionStream('gzip')));
  } catch (e) {
    throw new BundleError('damaged', `The bundle did not unpack: ${e?.message ?? e}`, address, answer);
  }
  if (files.size === 0) throw new BundleError('damaged', 'The bundle has no files.', address, answer);
  return files;
}

export function resourceLoader(files) {
  return (type, name, defaultUri) => {
    if (type === 'dotnetjs') return null;
    const path = /(?:^|\/)_framework\/([^?#]+)/.exec(String(defaultUri))?.[1] ?? name;
    const bytes = files.get(decodeURIComponent(path));
    if (bytes == null) return undefined;
    const contentType = path.endsWith('.wasm') ? 'application/wasm' : 'application/octet-stream';
    return Promise.resolve(new Response(bytes, { headers: { 'Content-Type': contentType } }));
  };
}

async function read(response, progress) {
  const total = Number(response.headers.get('content-length')) || null;
  const reader = response.body.getReader();
  const chunks = [];
  let length = 0;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    chunks.push(value);
    length += value.length;
    progress?.(length, total);
  }
  const bytes = new Uint8Array(length);
  let at = 0;
  for (const chunk of chunks) {
    bytes.set(chunk, at);
    at += chunk.length;
  }
  return bytes;
}

function hex(buffer) {
  return [...new Uint8Array(buffer)].map(b => b.toString(16).padStart(2, '0')).join('');
}

async function untar(stream) {
  const files = new Map();
  const reader = stream.getReader();
  const header = new Uint8Array(512);
  let headerFill = 0;
  let file = null;
  let fileFill = 0;
  let skip = 0;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    let at = 0;
    while (at < value.length) {
      const left = value.length - at;
      if (skip > 0) {
        const n = Math.min(skip, left);
        skip -= n;
        at += n;
      } else if (file != null) {
        const n = Math.min(file.length - fileFill, left);
        file.set(value.subarray(at, at + n), fileFill);
        fileFill += n;
        at += n;
        if (fileFill === file.length) {
          skip = (512 - file.length % 512) % 512;
          file = null;
        }
      } else {
        const n = Math.min(512 - headerFill, left);
        header.set(value.subarray(at, at + n), headerFill);
        headerFill += n;
        at += n;
        if (headerFill < 512) continue;
        headerFill = 0;
        const name = field(header, 0, 100);
        if (name === '') continue;
        const size = parseInt(field(header, 124, 12), 8) || 0;
        const kind = header[156];
        if (kind === 0x30 || kind === 0) {
          const prefix = field(header, 345, 155);
          file = new Uint8Array(size);
          fileFill = 0;
          files.set(prefix ? `${prefix}/${name}` : name, file);
          if (size === 0) file = null;
        } else {
          skip = Math.ceil(size / 512) * 512;
        }
      }
    }
  }
  if (file != null || headerFill > 0) throw new Error('The tar ends inside a file.');
  return files;
}

function field(header, start, length) {
  let end = start;
  while (end < start + length && header[end] !== 0) end++;
  return new TextDecoder().decode(header.subarray(start, end)).trim();
}
