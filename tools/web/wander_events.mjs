const encoder = new TextEncoder();
const allowed = ["wander_clicked", "street_playable"].map((name) => [name, encoder.encode(name)]);
const maxBytes = Math.max(...allowed.map(([, bytes]) => bytes.length));

function empty(status, headers = {}) {
  return new Response(null, { status, headers: { "Cache-Control": "no-store", ...headers } });
}

async function readEvent(body) {
  if (!body) return null;
  const reader = body.getReader();
  const bytes = new Uint8Array(maxBytes);
  let length = 0;
  try {
    while (true) {
      const { value, done } = await reader.read();
      if (done) break;
      if (length + value.length > maxBytes) {
        void reader.cancel().catch(() => {});
        return null;
      }
      bytes.set(value, length);
      length += value.length;
    }
  } catch {
    return null;
  } finally {
    reader.releaseLock();
  }
  return allowed.find(([, value]) => value.length === length && value.every((b, i) => b === bytes[i]))?.[0] ?? null;
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (url.pathname !== "/events/wander") return env.ASSETS.fetch(request);
    if (request.method !== "POST") return empty(405, { Allow: "POST" });
    const site = request.headers.get("Sec-Fetch-Site");
    const origin = request.headers.get("Origin");
    // no-referrer can make the Origin header null; Fetch Metadata still reports same-origin.
    if ((site && site !== "same-origin") || (origin && origin !== "null" && origin !== url.origin) ||
        (site !== "same-origin" && origin !== url.origin)) return empty(403);
    if (request.headers.get("Sec-GPC") === "1" || request.headers.get("DNT") === "1") return empty(204);
    if (url.search || request.headers.get("Content-Type")?.split(";")[0].trim().toLowerCase() !== "text/plain") return empty(400);
    if (Number(request.headers.get("Content-Length")) > maxBytes) return empty(413);
    const event = await readEvent(request.body);
    if (!event) return empty(400);
    try {
      env.WANDER_ANALYTICS.writeDataPoint({ indexes: [event], blobs: [event] });
      return empty(204);
    } catch {
      return empty(503);
    }
  },
};
