# 0249. The browser app's page and workers load the runtime from the bundle in memory

Status: Accepted

## Context

The site has the runtime's bundle, `simfell.<SHA-256>.tar.gz` (see `0259-build-tools-browser-runtime-bundle.md`). The bundle's
name has its hash, so the browser's kept copy at that address is the bundle. A tar is 512-byte blocks: a header with the
file's name and size, then the file padded to a block. The native runtime compiles as it streams, and that compile needs
a response with Content-Type `application/wasm`. Outside a secure context the browser has no `crypto.subtle`, and so no
hash API. A report of a failed download needs GitHub Pages' answer: the server, its cache and the request's IDs.

## Decision

- `loadBundle` downloads the bundle and unpacks it to a `Map` of each file's path under `_framework` to its bytes. With
  `verify`, it checks the download's SHA-256 against the hash in the bundle's name. It skips the check when
  `crypto.subtle` is missing.
- `untar` reads the ustar stream into one array per regular file, sized from the file's header, as the bytes arrive. The
  whole tar is never in memory at once.
- `BundleError.kind` is `'unreachable'` (no answer, or a download that stopped), `'status'` (an answer other than the file,
  with its code in `answer.code`) or `'damaged'` (bytes that are not the named bundle, a bundle that does not unpack, or one
  with no files). `answer` has the server's status and the headers of `ReportedHeaders`: `retry-after`, `age`, `x-cache`,
  `x-served-by`, `x-github-request-id`, `x-fastly-request-id`, `etag`, `last-modified` and `content-length`. `detail` has
  the lines for a report.
- `resourceLoader` is the runtime's `loadBootResource` and `withResourceLoader` loader. It answers each file the bundle has
  from memory with no request. It leaves the runtime's scripts (type `dotnetjs`) to the runtime, which imports them by
  address, and the runtime loads any file the bundle lacks itself. A `.wasm` file's response has Content-Type
  `application/wasm`; every other file's has `application/octet-stream`.
- `splash.js` `loadFiles` requests the bundle with cache mode `force-cache`, so the browser's kept copy needs no request.
  After Reset cache it uses cache mode `reload`, and the bundle comes from the server.
- Each sim worker takes the runtime's files from the page's bundle, the address in its `?bundle=` parameter, with cache
  mode `force-cache`. The browser kept that bundle when the page started, so a worker's runtime costs one request in
  place of one per file, and no request while the browser has the bundle. The worker clears the files' `Map` once its
  runtime has started.

## Code

- `src/FellowshipSim.Web/wwwroot/bundle.js`: `loadBundle`, `untar`, `BundleError`, `ReportedHeaders`, `resourceLoader`
- `src/FellowshipSim.Web/wwwroot/splash.js`: `loadFiles`
- `src/FellowshipSim.Web/wwwroot/sim/worker.js`
- `src/FellowshipSim.Web/wwwroot/sim/simPool.js`: `spawn`
