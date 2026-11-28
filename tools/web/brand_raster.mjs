// Raster copies of Ochrebound's marks, drawn by Chromium from the same sources as the page (owner, 28 Nov 2026):
//   * Unity: Resources/Menu/wordmark.png (2400 px wide, transparent) for the desktop title's engraved logotype.
//   * Share card: tools/web/menu/og-card.jpg, 1200x630: the Folio's colour drawing, a parchment wash on the left, the
//     wordmark, the creed and the address, set in the self-hosted Cormorant.
//   node tools/web/brand_raster.mjs
import { chromium } from "playwright-core";
import fs from "node:fs";
import path from "node:path";

const ROOT = "/mnt/d/ochrebound";
const MENU = path.join(ROOT, "tools/web/menu");
const svg = fs.readFileSync(path.join(MENU, "wordmark.svg"), "utf8");
const vb = svg.match(/viewBox="([-\d. ]+)"/)[1].split(" ").map(Number);
const aspect = vb[3] / vb[2];
const b64 = (f) => fs.readFileSync(f).toString("base64");

const browser = await chromium.launch({ executablePath: process.env.OCHRE_CHROMIUM || undefined });
try {
  // the wordmark alone, transparent
  {
    const W = 2400, H = Math.round(W * aspect);
    const page = await browser.newPage({ viewport: { width: W, height: H }, deviceScaleFactor: 1 });
    await page.setContent(`<html><body style="margin:0;background:transparent">${svg.replace(/width="[\d.]+" height="[\d.]+"/, `width="${W}" height="${H}"`)}</body></html>`);
    const out = path.join(ROOT, "unity/Ochrebound/Assets/Ochrebound/Resources/Menu/wordmark.png");
    await page.screenshot({ path: out, omitBackground: true, clip: { x: 0, y: 0, width: W, height: H } });
    fs.copyFileSync(out, path.join(MENU, "wordmark.png"));
    console.log("wordmark.png", W, H);
    await page.close();
  }
  // the share card
  {
    const page = await browser.newPage({ viewport: { width: 1200, height: 630 }, deviceScaleFactor: 1 });
    const html = `<!doctype html><html><head><style>
      @font-face { font-family: "Cormorant Garamond"; font-weight: 600; font-style: normal; src: url(data:font/woff2;base64,${b64(path.join(MENU, "fonts/cormorant-600.woff2"))}) format("woff2"); }
      @font-face { font-family: "Cormorant Garamond"; font-weight: 600; font-style: italic; src: url(data:font/woff2;base64,${b64(path.join(MENU, "fonts/cormorant-600i.woff2"))}) format("woff2"); }
      html, body { margin: 0; width: 1200px; height: 630px; overflow: hidden; background: #f3e9dc; }
      .art { position: absolute; inset: 0; background: url(data:image/webp;base64,${b64(path.join(MENU, "folio_colour.webp"))}) 62% 50% / cover no-repeat; }
      .wash { position: absolute; inset: 0; background: linear-gradient(90deg, rgba(243,233,220,.96) 0%, rgba(243,233,220,.9) 36%, rgba(243,233,220,0) 66%); }
      .mark { position: absolute; left: 72px; top: 196px; width: 560px; }
      .mark svg { width: 100%; height: auto; display: block; }
      .creed { position: absolute; left: 76px; top: 268px; font: italic 600 31px "Cormorant Garamond", serif; letter-spacing: .06em; color: #583f30; }
      .rule { position: absolute; left: 76px; top: 330px; width: 96px; height: 5px; background: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 6' preserveAspectRatio='none'%3E%3Cpath d='M0 3.4 C20 2.4 45 2.2 70 2.6 C85 2.8 95 3 100 3.2 L100 3.6 C92 3.9 80 4.1 62 4.2 C40 4.3 18 4.1 0 3.8 Z' fill='%239a3b22'/%3E%3C/svg%3E") center / 100% 100% no-repeat; opacity: .8; }
      .line { position: absolute; left: 76px; top: 360px; width: 470px; font: italic 600 25px/1.35 "Cormorant Garamond", serif; color: #583f30; }
      .url { position: absolute; left: 76px; bottom: 54px; font: 600 17px "Cormorant Garamond", serif; letter-spacing: .2em; color: rgba(42,27,18,.72); text-transform: uppercase; }
    </style></head><body><div class="art"></div><div class="wash"></div>
      <div class="mark">${svg}</div>
      <div class="creed">To the world, for the world.</div><i class="rule"></i>
      <div class="line">Walk the sunlit quarter of the Ochre Basin, beneath the Giants.</div>
      <div class="url">ochrebound.ibrahim-sultan.workers.dev</div></body></html>`;
    await page.setContent(html, { waitUntil: "load" });
    await page.evaluate(() => document.fonts.ready);
    await page.screenshot({ path: path.join(MENU, "og-card.jpg"), type: "jpeg", quality: 88 });
    console.log("og-card.jpg 1200x630", fs.statSync(path.join(MENU, "og-card.jpg")).size);
    await page.close();
  }
} finally {
  await browser.close();
}
