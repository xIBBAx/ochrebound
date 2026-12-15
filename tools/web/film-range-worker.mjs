// Cloudflare's static-assets origin does not honor Range on a cold asset.
// Route only the direct opening MP4 here. The MSE fragments and all other
// assets continue through the static path without Worker invocations.
const filmPath = "/film/opening.mp4";

function toRange(header, length) {
  const spec = /^bytes=(\d*)-(\d*)$/i.exec(header);
  if (!spec || (!spec[1] && !spec[2]) || !length) return null;
  // BigInt lets us clamp a valid but very large end instead of overflowing.
  const size = BigInt(length);
  if (!spec[1]) {
    const tail = BigInt(spec[2]);
    if (!tail) return null;
    return [tail >= size ? 0 : Number(size - tail), length - 1];
  }
  const start = BigInt(spec[1]);
  const end = spec[2] ? BigInt(spec[2]) : size - 1n;
  if (start >= size || end < start) return null;
  return [Number(start), Number(end < size ? end : size - 1n)];
}

function matchesIfRange(value, response) {
  if (!value) return true;
  if (value.startsWith('"')) return value === response.headers.get("etag");
  if (value.startsWith("W/")) return false;
  const modified = response.headers.get("last-modified");
  const when = Date.parse(value);
  return modified !== null && Number.isFinite(when) && Date.parse(modified) === when;
}

function clip(body, start, length) {
  const reader = body.getReader();
  return new ReadableStream({
    async pull(controller) {
      while (length) {
        const {value, done} = await reader.read();
        if (done) throw new Error("Opening film origin ended inside the requested range");
        if (start >= value.byteLength) {
          start -= value.byteLength;
          continue;
        }
        const part = value.subarray(start, start + length);
        controller.enqueue(part);
        length -= part.byteLength;
        start = 0;
        if (length) return; // honor downstream backpressure
      }
      controller.close();
      await reader.cancel();
    },
    cancel(reason) { return reader.cancel(reason); },
  });
}

export default {
  async fetch(request, env, ctx) {
    if (new URL(request.url).pathname !== filmPath ||
        !["GET", "HEAD"].includes(request.method)) {
      return env.ASSETS.fetch(request);
    }
    const range = request.method === "GET" ? request.headers.get("range") : null;
    const reqHeaders = new Headers(request.headers);
    reqHeaders.delete("range");
    reqHeaders.delete("if-range");
    if (range) reqHeaders.set("accept-encoding", "identity");
    const asset = await env.ASSETS.fetch(new Request(request, {headers: reqHeaders}));
    // Preserve redirects, cache validators (304), missing assets and errors.
    if (asset.status !== 200) return asset;

    const headers = new Headers(asset.headers);
    // The static asset binding can omit Content-Length even though the
    // edge adds it to the final response. The site builder records the
    // exact size on this asset so we can stream ranges without reading it all.
    const rawLength = headers.get("content-length") ?? headers.get("x-ochre-film-length");
    const length = Number(rawLength);
    const encoding = headers.get("content-encoding");
    if (!rawLength || !Number.isSafeInteger(length) || length < 0 ||
        (encoding !== null && encoding.toLowerCase() !== "identity")) {
      return asset;
    }
    // Unsupported units and multipart ranges are served as ordinary full
    // responses; this endpoint only implements a single byte range.
    if (!range || !/^bytes=/i.test(range) || range.includes(",") || !asset.body ||
        !matchesIfRange(request.headers.get("if-range"), asset)) {
      return asset;
    }
    headers.set("accept-ranges", "bytes");
    const span = range.length <= 256 ? toRange(range, length) : null;
    if (!span) {
      ctx.waitUntil(asset.body.cancel());
      headers.set("content-range", "bytes */" + length);
      headers.set("cache-control", "no-store");
      headers.set("content-length", "0");
      return new Response(null, {status: 416, headers});
    }
    const [start, end] = span;
    const count = end - start + 1;
    const {readable, writable} = new FixedLengthStream(count);
    // Workers calculates Content-Length from the fixed-length body.
    // A 206 is not cached as a complete asset.
    headers.set("content-length", String(count));
    headers.set("content-range", "bytes " + start + "-" + end + "/" + length);
    ctx.waitUntil(clip(asset.body, start, count).pipeTo(writable));
    return new Response(readable, {status: 206, headers});
  },
};
