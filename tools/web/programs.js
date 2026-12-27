  // The browser hands every shader program to the graphics driver's compiler, and the engine waits for each one. On a first
  // visit (Windows, Direct3D) the title stood still for up to ten seconds in all while the turning world got ready. The same
  // programs, recorded from this very build (programs_record.cjs), are linked while the street downloads: two at a time, in
  // a small context of their own that nobody waits for. The browser keeps what it compiled, so the engine's own links are
  // answered at once. Nothing depends on this: without the list, or if it stops half way, everything works as it did.
  let linkingAhead = false;
  function programsAhead() {
    if (linkingAhead || !M.programsUrl || !hw.parallelCompile || hw.swRenderer || !/Chrom(e|ium)\//.test(navigator.userAgent)) return null;
    linkingAhead = true;
    return fetch(M.programsUrl.url).then((r) => { if (!r.ok) throw new Error("HTTP " + r.status); return r.json(); }).then(linkAhead)
      .catch((e) => console.info("Ochrebound: the programs were not linked ahead: " + e));
  }
  // extensions: the ones the engine's own context has, in its order. The browser finds a program again only for a context that has
  // the very same ones: the translator's work depends on them.
  // programs: [{ text:[vertex, fragment], bind:[[place, name]...], feed:[names, mode]?, cost:ms }], in the order the engine asks
  async function linkAhead({ extensions, programs: list }) {
    const canvas = document.createElement("canvas"); canvas.width = canvas.height = 4;
    const gl = canvas.getContext("webgl2", { alpha: false, depth: true, stencil: true, antialias: false, powerPreference: "high-performance" });
    if (!gl) return;
    for (const name of extensions) gl.getExtension(name);
    const parallel = gl.getExtension("KHR_parallel_shader_compile"), begun = new Set();
    const link = (r) => {
      const p = gl.createProgram();
      r.text.forEach((text, i) => { const s = gl.createShader(i ? gl.FRAGMENT_SHADER : gl.VERTEX_SHADER); gl.shaderSource(s, text); gl.compileShader(s); gl.attachShader(p, s); });
      for (const [place, name] of r.bind) gl.bindAttribLocation(p, place, name);
      if (r.feed) gl.transformFeedbackVaryings(p, r.feed[0], r.feed[1]);
      gl.linkProgram(p); return p;
    };
    const lane = async (order) => {
      for (const i of order) {
        if (begun.has(i)) continue; begun.add(i);
        const p = link(list[i]);
        while (!gl.isContextLost() && !gl.getProgramParameter(p, parallel.COMPLETION_STATUS_KHR)) await new Promise((r) => setTimeout(r, 30));
        if (gl.isContextLost()) return;
      }
    };
    const asked = list.map((_, i) => i);
    if (parallel) await Promise.all([lane(asked), lane([...asked].sort((a, b) => list[b].cost - list[a].cost))]);   // the engine's order, and the longest first
    mark("programs-ahead");
    const lose = gl.getExtension("WEBGL_lose_context"); if (lose) lose.loseContext();
  }
