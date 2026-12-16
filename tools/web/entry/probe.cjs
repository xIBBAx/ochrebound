"use strict";

// Installed before Unity registers its first animation callback. Do not read
// pixels, allocate GPU queries or take screenshots in the measured window.
module.exports = function probe({hour, quality}) {
  localStorage.setItem("ochre.options", JSON.stringify({
    schema_version:2, quality, sun_hour:hour, hour_clock:0
  }));
  localStorage.setItem("ochre.film", "skip");
  const data = {
    start:null, click:null, viewport:[innerWidth,innerHeight],
    draws:[], raf:[], centers:[], msaa:[], phase:[], faults:[], changes:[], setup:[], shifts:[], stalls:[]
  };
  const now = () => performance.now();
  const observe = (type, callback) => {
    if (!PerformanceObserver.supportedEntryTypes.includes(type)) {
      data.faults.push("missing observer " + type);
      return;
    }
    new PerformanceObserver(records => records.getEntries().forEach(callback))
      .observe({type,buffered:true});
  };
  observe("longtask", event => data.stalls.push([event.startTime,event.duration]));
  observe("layout-shift", event => {
    if (!event.hadRecentInput) data.shifts.push([event.startTime,event.value]);
  });
  addEventListener("securitypolicyviolation", e => data.faults.push(e.effectiveDirective));
  addEventListener("webglcontextlost", () => data.faults.push("context lost"), true);

  const gl = WebGL2RenderingContext.prototype;
  let calls = 0, context, sampling = true;
  const live = new WeakSet();
  for (const name of ["drawElements","drawElementsInstanced","drawArrays","drawArraysInstanced"]) {
    const submit = gl[name];
    gl[name] = function() {
      if (sampling && (this === context || this.canvas.id === "cv")) {
        calls++;
        context = this;
      }
      return submit.apply(this,arguments);
    };
  }
  let textures = 0;
  // BC7 mip storage and transfers are two independent observations. A full
  // chain must have every level exactly once. No per-frame GPU readback.
  const blocks = data.bc7 = {storage:[], uploads:[], deleted:0};
  const registered = new WeakSet();
  const compressed = format => format === 0x8e8c || format === 0x8e8d;
  const upload = gl.compressedTexSubImage2D;
  gl.compressedTexSubImage2D = function(target,level,x,y,w,h,format) {
    if (this.canvas.id === "cv" && target === this.TEXTURE_2D && compressed(format))
      blocks.uploads.push([level,x,y,w,h,format]);
    return upload.apply(this,arguments);
  };
  for (const name of ["compileShader","linkProgram","createTexture","deleteTexture",
    "texStorage2D","texStorage3D","renderbufferStorage","renderbufferStorageMultisample"]) {
    const setup = gl[name];
    gl[name] = function() {
      const result = setup.apply(this,arguments);
      if (this.canvas.id === "cv") {
        if (name === "renderbufferStorageMultisample" && sampling && data.start === null)
          data.msaa.push([arguments[1],arguments[3],arguments[4]]);
        if (name === "createTexture" && result) {
          textures++;
          live.add(result);
        }
        if (name === "texStorage2D" && arguments[0] === this.TEXTURE_2D && compressed(arguments[2])) {
          const texture = this.getParameter(this.TEXTURE_BINDING_2D);
          if (!texture || registered.has(texture)) data.faults.push("untracked BC7 storage");
          else registered.add(texture);
          blocks.storage.push(Array.from(arguments).slice(1));
        }
        if (name === "deleteTexture") {
          if (live.delete(arguments[0])) textures--;
          if (registered.delete(arguments[0])) blocks.deleted++;
        }
        if (sampling && data.start !== null && name !== "deleteTexture") data.setup.push([now(),name]);
      }
      return result;
    };
  }
  const request = window.requestAnimationFrame;
  window.requestAnimationFrame = function(callback) {
    return request.call(window, time => {
      const n = calls;
      const r = callback(time);
      if (calls > n) data.draws.push([time,calls-n]);
      return r;
    });
  };
  function tick(time) {
    data.raf.push([time]);
    if (data.start !== null) {
      const box = document.getElementById("cv").getBoundingClientRect();
      data.centers.push([time,box.x+box.width/2,box.y+box.height/2]);
      if (time - data.start > 2060) {
        sampling = false;
        return;
      }
    }
    request.call(window,tick);
  }
  request.call(window,tick);
  const size = () => {
    const cv = document.getElementById("cv");
    return [cv.width,cv.height,cv.clientWidth,cv.clientHeight];
  };
  const onWander = e => e.target.closest?.("#wander");
  const down = e => {
    if (data.start !== null || !onWander(e) ||
        (e.type === "keydown" && !["Enter"," "].includes(e.key))) return;
    data.start = now();
    data.base = size();
    new MutationObserver(rows => {
      if (sampling) for (const r of rows) data.changes.push([now(),r.attributeName]);
    }).observe(document.getElementById("cv"), {attributeFilter:["width","height"]});
  };
  addEventListener("pointerdown", down, true);
  addEventListener("keydown", down, true);
  addEventListener("click", e => {
    if (onWander(e) && data.click === null) data.click = now();
  }, true);

  window.entryProbe = {
    bind() {
      const menu = window.ochreWindow;
      const draw = menu.draw;
      if (typeof draw !== "function") throw Error("Missing title clock");
      menu.draw = function(seconds,x,y) {
        if (sampling && data.start !== null) data.phase.push([now()-data.start,seconds,x,y]);
        return draw.apply(this,arguments);
      };
    },
    snapshot() {
      return {
        focus:document.activeElement?.id,
        selected:Array.from(document.querySelectorAll("#menu .on, #foot-l .on"), b => b.id),
        active:window.ochreWindow.active,
        title:!document.getElementById("title").hidden,
        context:!!context && !context.isContextLost(),
        textures, bc7:[blocks.storage.length,blocks.uploads.length,blocks.deleted]
      };
    },
    finish() {
      return {...data,end:size(),focus:document.activeElement?.id,playable:window.ochreBootReport().marks.playable};
    }
  };
};
