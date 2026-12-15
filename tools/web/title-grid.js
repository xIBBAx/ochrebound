// Place the binding before the web player or its script is available.
// The paper, the visible street and a return from either book use this same grid.
(function () {
  const title = document.getElementById("title");
  const grid = n => Math.round(n / 4) * 4;
  function hour(o) {
    if (!o.hour_clock) return o.sun_hour || 0;
    const n = new Date(), m = n.getHours() * 60 + n.getMinutes();
    const day = Math.floor((new Date(n.getFullYear(), n.getMonth(), n.getDate()) - new Date(n.getFullYear(), 0, 1)) / 86400000) + 1;
    const half = Math.floor(Math.round(720 + 150 * Math.cos(2 * Math.PI * (day - 172) / 365.25)) / 2);
    return m < 720 - half ? 4 : m < 900 - half ? 1 : m < 660 + half ? 0 : m < 790 + half ? 2 : 4;
  }
  function place(o) {
    const w = innerWidth, h = innerHeight, short = h < 680, slim = w < 1050 || w < 1.46 * h;
    const left = grid(Math.max(48, Math.min(w * .078, h * .165)));
    const top = grid(h * (short ? .096 : .199));
    const measure = grid(Math.min(w * (slim ? .40 : .283), h * .56));
    const step = grid(Math.max(36, Math.min(h * .068, w * .043)));
    const cap = grid(measure * .09006);
    const scale = Math.min(1.25, o.ui_scale || 1);
    const row = short ? .33 : .452 + Math.max(0, scale - 1) * .112;
    const list = grid(Math.min(h * row, h - step * 4 - (short ? 68 : 128)));
    const small = Math.max(16, Math.min(32, grid(Math.min(h * .019, w * .014) * scale)));
    const heel = grid(Math.max(w * (slim ? .74 : .55), small * 43));
    const tokens = { left, top, measure, cap, list, step, small, heel, hem:grid(short ? 8 : h * .042),
      action:Math.max(22, grid(Math.min(step * .438, w * .018) * scale)),
      lead:Math.max(32, grid(Math.min(step * .80, w * .034) * scale)) };
    for (const name in tokens) title.style.setProperty("--" + name, tokens[name] + "px");
    return tokens;
  }
  function tint(o) {
    const light = hour(o);
    title.dataset.light = String(light);
    title.classList.toggle("night", light === 3 || light === 4);
    return light;
  }
  let options = null;
  try { options = JSON.parse(localStorage.getItem("ochre.options")); }
  catch (e) { /* The first visit also works without storage. */ }
  const initial = options && options.schema_version === 2 ? options : {};
  tint(initial);
  place(initial);
  window.ochreFolio = { place, tint };
})();