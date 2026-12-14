// node tools/web/tier_check.mjs: the page's tier rules (menu/tiers.js) against the machines the C# EditMode tests use
// (Tests/EditMode/HardwareTierTests.cs, web variants) plus the owner's own laptop as Chrome reports it.
import fs from "node:fs"; import vm from "node:vm"; import path from "node:path";
const here = path.dirname(new URL(import.meta.url).pathname);
const ctx = { globalThis: {} }; ctx.globalThis = ctx; vm.createContext(ctx);
vm.runInContext(fs.readFileSync(path.join(here, "menu/tiers.js"), "utf8"), ctx);
const T = ctx.OchreTiers;
const cases = [
  ["SwiftShader", { cores: 8, memMB: 8192, gpu: "ANGLE (Google, Vulkan 1.3.0 (SwiftShader Device (Subzero)), SwiftShader driver)", webTier: -1 }, 0],
  ["4-thread Intel UHD laptop", { cores: 4, memMB: 8192, gpu: "ANGLE (Intel, Intel(R) UHD Graphics 620 Direct3D11 vs_5_0 ps_5_0)", webTier: -1 }, 0],
  ["8-thread Intel UHD, 8 GB", { cores: 8, memMB: 8192, gpu: "ANGLE (Intel, Intel(R) UHD Graphics 630 Direct3D11)", webTier: -1 }, 1],
  ["Intel Arc is dedicated", { cores: 16, memMB: 8192, gpu: "ANGLE (Intel, Intel(R) Arc(TM) A770 Graphics Direct3D11)", webTier: -1 }, 3],
  ["RTX desktop", { cores: 16, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", webTier: 3 }, 3],
  ["RTX capped by benchmark tier 1", { cores: 16, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 3060 Direct3D11)", webTier: 1 }, 1],
  ["masked renderer, roomy", { cores: 8, memMB: 8192, gpu: "WebKit WebGL", webTier: -1 }, 2],
  ["masked renderer, small", { cores: 4, memMB: 4096, gpu: "WebKit WebGL", webTier: -1 }, 1],
  ["owner's laptop (GTX 1660 Ti, 12 threads)", { cores: 12, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce GTX 1660 Ti Direct3D11 vs_5_0 ps_5_0, D3D11)", webTier: -1 }, 3],
  ["GTX 1660 Ti on battery", { cores: 12, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce GTX 1660 Ti Direct3D11)", webTier: -1, batteryKnown: true, onBattery: true }, 1],
  ["GTX 1660 Ti low battery", { cores: 12, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce GTX 1660 Ti Direct3D11)", webTier: -1, batteryKnown: true, onBattery: true, lowBattery: true }, 0],
  ["GTX 1660 Ti with 2 Ochrebound tabs", { cores: 12, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce GTX 1660 Ti Direct3D11)", webTier: -1, tabs: 2 }, 1],
  ["GTX 1660 Ti with 3 Ochrebound tabs", { cores: 12, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce GTX 1660 Ti Direct3D11)", webTier: -1, tabs: 3 }, 0],
  ["RTX under fair browser load (many tabs)", { cores: 16, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", webTier: 3, pressure: 1 }, 2],
  ["RTX under heavy browser load (serious)", { cores: 16, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", webTier: 3, pressure: 2 }, 1],
  ["RTX under critical system load", { cores: 16, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", webTier: 3, pressure: 3 }, 0],
  ["RTX under memory pressure", { cores: 16, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", webTier: 3, memPressure: true }, 1],
  ["RTX recovering after WebGL context lost", { cores: 16, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", webTier: 3, ctxLost: true }, 1],
  ["Firefox RTX desktop (deviceMemory omitted)", { cores: 16, memMB: 0, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", webTier: -1 }, 3],
  ["Apple Silicon M3 Pro (Safari/macOS, deviceMemory omitted)", { cores: 12, memMB: 0, gpu: "Apple M3 Pro", webTier: -1 }, 3],
  ["Apple Silicon Safari generic Apple GPU (8 cores)", { cores: 8, memMB: 0, gpu: "Apple GPU", webTier: -1 }, 2],
  ["Desktop without EXT_texture_compression_bptc", { cores: 16, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", webTier: 3, noBptc: true }, 1],
  ["Desktop with 4K MAX_TEXTURE_SIZE limit", { cores: 16, memMB: 8192, gpu: "ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", webTier: 3, smallMaxTex: true }, 1],
];
let bad = 0;
for (const [name, p, want] of cases) { const r = T.classify(p); const ok = r.tier === want; if (!ok) bad++; console.log(`${ok ? "ok  " : "FAIL"} ${name}: ${T.LABEL[r.tier]} (${r.why})${ok ? "" : " expected " + T.LABEL[want]}`); }
const dpr = [T.maxDpr({ quality: -1, cool_laptop: 0 }, 0), T.maxDpr({ quality: -1, cool_laptop: 1 }, 3), T.maxDpr({ quality: 2, cool_laptop: 0 }, 0)];
const okd = dpr[0] === 1 && dpr[1] === 1.25 && dpr[2] === 1.5; if (!okd) bad++;
console.log(`${okd ? "ok  " : "FAIL"} canvas ceilings: Eco ${dpr[0]}, Cool laptop on Painterly High ${dpr[1]}, Balanced preset on an Eco machine ${dpr[2]}`);
// Painterly High chosen: the display's native pixels at full scale (owner, 3 Dec 2026: High on the web is the editor's image)
const hi = T.resolve({ quality: 3, cool_laptop: 0, fps_cap: -1, render_scale: 0 }, 0), okh = hi.dpr >= 3 && hi.scale === 1; if (!okh) bad++;
console.log(`${okh ? "ok  " : "FAIL"} Painterly High chosen on any machine: canvas ceiling ${hi.dpr}, render scale ${hi.scale}`);
// the chosen High supersamples to the editor's 4K: 1080p window -> 2.0 (3840 px), 1440p -> 1.5, a 4K screen at 1x -> native,
// a 4K screen at 2x (1920 CSS px) -> native 2.0; Auto on the same machine never supersamples; Cool laptop never does
const hiOpt = { quality: 3, cool_laptop: 0 }, auto = { quality: -1, cool_laptop: 0 };
const ss = [T.canvasRatio(hiOpt, 3, 1, 1920), T.canvasRatio(hiOpt, 3, 1, 2560), T.canvasRatio(hiOpt, 3, 1, 3840), T.canvasRatio(hiOpt, 3, 2, 1920), T.canvasRatio(auto, 3, 1, 1920), T.canvasRatio({ quality: 3, cool_laptop: 1 }, 3, 1, 1920)];
const okss = ss[0] === 2 && ss[1] === 1.5 && ss[2] === 1 && ss[3] === 2 && ss[4] === 1 && ss[5] === 1; if (!okss) bad++;
console.log(`${okss ? "ok  " : "FAIL"} chosen High renders as wide as the editor's Game view: ${ss.slice(0, 4).join(", ")}; Auto ${ss[4]}; Cool laptop ${ss[5]}`);
// Preset ordering lightest -> heaviest and Cool laptop preset-sync display
const orderOk = JSON.stringify(T.LABEL) === JSON.stringify(["Eco", "Laptop Cool", "Balanced", "Painterly High"]);
if (!orderOk) bad++;
console.log(`${orderOk ? "ok  " : "FAIL"} preset order lightest to heaviest: ${T.LABEL.join(" -> ")}`);
const coolLabels = [
  T.coolLaptopLabel({ quality: 0, cool_laptop: 0 }, 3),
  T.coolLaptopLabel({ quality: 1, cool_laptop: 0 }, 3),
  T.coolLaptopLabel({ quality: 2, cool_laptop: 0 }, 3),
  T.coolLaptopLabel({ quality: 3, cool_laptop: 0 }, 3),
  T.coolLaptopLabel({ quality: 3, cool_laptop: 1 }, 3),
  T.coolLaptopLabel({ quality: -1, cool_laptop: 0 }, 1),
  T.coolLaptopLabel({ quality: -1, cool_laptop: 0 }, 3),
];
const coolOk = coolLabels[0] === "On (from preset)" && coolLabels[1] === "On (from preset)"
  && coolLabels[2] === "Off" && coolLabels[3] === "Off" && coolLabels[4] === "On"
  && coolLabels[5] === "On (from preset)" && coolLabels[6] === "Off";
if (!coolOk) bad++;
console.log(`${coolOk ? "ok  " : "FAIL"} cool laptop label sync: ${coolLabels.join(", ")}`);
console.log(bad ? `${bad} FAILED` : "all passed"); process.exit(bad ? 1 : 0);
