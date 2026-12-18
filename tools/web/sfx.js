// @ts-check
// Owned by the Unity player's AudioContext. Fetch/decode jobs are bounded and there is no delayed play queue.
(() => {
  /** @typedef {{node: AudioBufferSourceNode, shape: GainNode, pan: StereoPannerNode, lp: BiquadFilterNode, send: GainNode}} Voice */
  /** @typedef {{file: string, urgent: boolean}} Load */

  /** @param {AudioContext} ctx @param {AudioNode} output @param {string} root */
  function createSoundscape(ctx, output, root) {
    const master = ctx.createGain();
    master.connect(output);
    const stage = ctx.createGain();
    stage.connect(master);
    const ui = ctx.createGain();
    ui.connect(master);
    const families = Array.from({length: 8}, () => ctx.createGain());
    for (let n = 0; n < families.length; n++) families[n].connect(n === 7 ? ui : stage);

    const wet = ctx.createGain();
    const sends = families.map(() => ctx.createGain());
    for (const send of sends) send.connect(wet);
    const air = ctx.createBiquadFilter();
    air.type = 'lowpass';
    air.frequency.value = 3400;
    wet.connect(air);
    const reflections = ctx.createChannelMerger(2);
    reflections.connect(stage);
    // A short, decorrelated basin return. Direct sources and the common return drop together.
    for (const [time, level, side] of [[.029, .32, 0], [.041, .29, 1], [.083, .22, 0], [.116, .21, 1], [.174, .173, 0], [.231, .163, 1], [.317, .118, 0], [.419, .11, 1], [.723, .066, 0], [.841, .061, 1]]) {
      const delay = ctx.createDelay(1);
      const gain = ctx.createGain();
      delay.delayTime.value = time;
      gain.gain.value = level;
      air.connect(delay);
      delay.connect(gain);
      gain.connect(reflections, 0, side);
    }

    /** @type {Map<string, AudioBuffer>} */
    const cache = new Map();
    /** @type {Map<number, Voice>} */
    const voices = new Map();
    /** @type {Load[]} */
    const queue = [];
    const queued = new Set();
    /** @type {WeakMap<AudioParam, number>} */
    const targets = new WeakMap();
    let active = 0, bytes = 0, closed = false;
    const abort = new AbortController();
    const maxDecoded = 52 * 1024 * 1024;
    master.gain.value = 0;
    stage.gain.value = 0;

    /** @param {AudioParam} p @param {number} value @param {number} glide */
    function move(p, value, glide) {
      if (Math.abs((targets.get(p) ?? -1) - value) < .00035) return;
      targets.set(p, value);
      const now = ctx.currentTime;
      if (typeof p.cancelAndHoldAtTime === 'function') p.cancelAndHoldAtTime(now);
      else { const previous = p.value; p.cancelScheduledValues(now); p.setValueAtTime(previous, now); }
      p.linearRampToValueAtTime(value, now + glide);
    }

    function pump() {
      if (closed || document.hidden) return;
      while (active < 2 && queue.length) {
        const load = queue.shift();
        if (!load) break;
        active++;
        fetch(root + load.file, {signal: abort.signal})
          .then(response => {
            if (!response.ok) throw new Error('Sound asset unavailable');
            return response.arrayBuffer();
          })
          .then(data => ctx.decodeAudioData(data))
          .then(buffer => {
            if (closed) return;
            const size = buffer.length * buffer.numberOfChannels * 4;
            for (const [key, old] of cache) {
              if (bytes + size <= maxDecoded) break;
              if ([...voices.values()].some(voice => voice.node.buffer === old)) continue;
              cache.delete(key);
              bytes -= old.length * old.numberOfChannels * 4;
            }
            if (bytes + size <= maxDecoded) { cache.set(load.file, buffer); bytes += size; }
          }).catch(() => {
            // The session retries on a later approach. Never fire an event whose clip wasn't ready.
          }).finally(() => {
            active--; queued.delete(load.file); pump();
          });
      }
    }

    /** @param {string} file @param {boolean} urgent */
    function warm(file, urgent) {
      if (closed || cache.has(file)) return;
      if (queued.has(file)) {
        const at = urgent ? queue.findIndex(item => item.file === file && !item.urgent) : -1;
        if (at >= 0) { queue.splice(at, 1); queue.unshift({file, urgent}); }
      } else if (queue.length < 100) {
        queued.add(file);
        if (urgent) queue.unshift({file, urgent}); else queue.push({file, urgent});
      }
      pump();
    }
    /** @param {Voice} voice */
    function disconnect(voice) {
      voice.node.disconnect();
      voice.shape.disconnect();
      voice.pan.disconnect();
      voice.lp.disconnect();
      voice.send.disconnect();
    }
    /** @param {number} slot */
    function stop(slot) {
      const voice = voices.get(slot);
      if (!voice) return;
      voices.delete(slot);
      move(voice.shape.gain, 0, .07);
      // A suspended context cannot advance to a scheduled stop. Dispose its one-shots immediately.
      if (ctx.state === 'running') voice.node.stop(ctx.currentTime + .075);
      else { voice.node.stop(); disconnect(voice); }
    }
    /** @param {number} slot @param {string} file @param {number} bus @param {number} rate @param {boolean} loop
      * @param {number} volume @param {number} pan @param {number} hz @param {number} send */
    function play(slot, file, bus, rate, loop, volume, pan, hz, send) {
      const buffer = cache.get(file);
      if (!buffer || closed || document.hidden || ctx.state !== 'running') return false;
      if (voices.has(slot)) stop(slot);
      cache.delete(file); cache.set(file, buffer);
      const node = ctx.createBufferSource();
      node.buffer = buffer; node.loop = loop; node.playbackRate.value = rate;
      const face = ctx.createBiquadFilter();
      face.type = 'lowpass'; face.frequency.value = hz; face.Q.value = .55;
      const shape = ctx.createGain(), stereo = ctx.createStereoPanner(), room = ctx.createGain();
      stereo.pan.value = pan;
      shape.gain.value = 0; room.gain.value = send;
      node.connect(face); face.connect(stereo); stereo.connect(shape); shape.connect(families[bus]);
      shape.connect(room); room.connect(sends[bus]);
      const voice = {node, shape, pan: stereo, lp: face, send: room};
      voices.set(slot, voice);
      node.onended = () => {
        if (voices.get(slot) === voice) voices.delete(slot);
        disconnect(voice);
      };
      node.start();
      move(shape.gain, volume, loop ? .23 : .012);
      return true;
    }
    /** @param {number} slot @param {number} volume @param {number} pan @param {number} hz @param {number} send */
    function place(slot, volume, pan, hz, send) {
      const voice = voices.get(slot);
      if (!voice) return;
      const glide = voice.node.loop ? .10 : .07;
      move(voice.shape.gain, volume, glide);
      move(voice.pan.pan, pan, glide);
      move(voice.lp.frequency, hz, glide);
      move(voice.send.gain, send, glide);
    }

    /** @param {number} value @param {number} detail @param {number} world @param {number} menu @param {number} open */
    function gains(value, detail, world, menu, open) {
      move(master.gain, value, .048);
      move(stage.gain, open, .085);
      move(ui.gain, menu, .06);
      for (let n = 0; n < 7; n++) {
        const gain = n < 3 ? detail : world;
        move(families[n].gain, gain, .085);
        move(sends[n].gain, gain, .085);
      }
    }
    function visibility() {
      if (document.hidden) {
        for (const [id, voice] of voices) if (!voice.node.loop) stop(id);
      } else pump();
    }
    document.addEventListener('visibilitychange', visibility);
    function close() {
      document.removeEventListener('visibilitychange', visibility);
      closed = true;
      abort.abort();
      for (const id of voices.keys()) stop(id);
      queue.length = 0; queued.clear(); cache.clear(); bytes = 0;
      // Keep the last ramp connected through its short release.
      move(master.gain, 0, .09);
      setTimeout(() => master.disconnect(), 140);
    }
    return {warm, play, place, stop, gains, close, ready: (/** @type {string} */ file) => cache.has(file)};
  }
  // Module-independent bridge for the emscripten library in Unity's player.
  Object.defineProperty(window, 'ochreCreateSoundscape', {value: createSoundscape, configurable: true});
})();
