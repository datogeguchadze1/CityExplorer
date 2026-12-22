// Renders the app icons (public/icons/*.png) from the lantern pin in public/favicon.svg, using a headless Edge or Chrome.
// Only needed when the artwork changes; the PNGs are committed.
//
//   node scripts/make-icons.mjs            (set BROWSER to the path of msedge.exe / chrome if it is not found)
import { spawn } from "node:child_process";
import { existsSync, mkdirSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const out = join(root, "public", "icons");
mkdirSync(out, { recursive: true });

const candidates = [
  process.env.BROWSER,
  "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",
  "C:/Program Files/Microsoft/Edge/Application/msedge.exe",
  "C:/Program Files/Google/Chrome/Application/chrome.exe",
  "/usr/bin/google-chrome",
  "/usr/bin/chromium",
].filter(Boolean);
const browser = candidates.find((p) => existsSync(p));
if (!browser) {
  console.error("No Edge/Chrome found. Set BROWSER to its path.");
  process.exit(1);
}

const BG = "#2a3142";
const PIN = `<path d="M32 10c-9.4 0-17 7.4-17 16.6C15 39.5 32 54 32 54s17-14.5 17-27.4C49 17.4 41.4 10 32 10z" fill="#ff7a66"/>
  <circle cx="32" cy="26.5" r="6.5" fill="${BG}"/>`;

// "any": the rounded square, as in the favicon. "maskable": full square with the pin inside the safe zone (Android crops it to a
// circle or squircle). "apple": full square (iOS rounds the corners itself) with the pin a little larger.
const art = {
  any: `<rect width="64" height="64" rx="14" fill="${BG}"/>${PIN}`,
  maskable: `<rect width="64" height="64" fill="${BG}"/><g transform="translate(32 32) scale(0.74) translate(-32 -32)">${PIN}</g>`,
  apple: `<rect width="64" height="64" fill="${BG}"/><g transform="translate(32 32) scale(0.92) translate(-32 -32)">${PIN}</g>`,
};
const icons = [
  ["icon-192.png", 192, "any"],
  ["icon-512.png", 512, "any"],
  ["icon-maskable-512.png", 512, "maskable"],
  ["apple-touch-icon.png", 180, "apple"],
];

const port = 9400 + Math.floor(Math.random() * 100);
const proc = spawn(
  browser,
  [
    "--headless=new",
    `--remote-debugging-port=${port}`,
    `--user-data-dir=${join(process.env.TEMP ?? "/tmp", `icons-${Date.now()}`)}`,
    "about:blank",
  ],
  { stdio: "ignore" },
);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let targets;
for (let i = 0; i < 40; i++) {
  try {
    targets = await (await fetch(`http://127.0.0.1:${port}/json`)).json();
    if (targets.length) break;
  } catch {}
  await sleep(500);
}
const ws = new WebSocket(targets.find((t) => t.type === "page").webSocketDebuggerUrl);
await new Promise((r) => (ws.onopen = r));
let id = 0;
const pending = new Map();
ws.onmessage = (m) => {
  const d = JSON.parse(m.data);
  if (d.id && pending.has(d.id)) {
    pending.get(d.id)(d);
    pending.delete(d.id);
  }
};
const send = (method, params = {}) =>
  new Promise((resolve) => {
    const i = ++id;
    pending.set(i, resolve);
    ws.send(JSON.stringify({ id: i, method, params }));
  });

for (const [file, size, kind] of icons) {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="${size}" height="${size}" style="display:block">${art[kind]}</svg>`;
  const html = `<!doctype html><html><body style="margin:0;background:transparent">${svg}</body></html>`;
  await send("Emulation.setDeviceMetricsOverride", {
    width: size,
    height: size,
    deviceScaleFactor: 1,
    mobile: false,
  });
  await send("Emulation.setDefaultBackgroundColorOverride", { color: { r: 0, g: 0, b: 0, a: 0 } });
  await send("Page.navigate", { url: "data:text/html;charset=utf-8," + encodeURIComponent(html) });
  await sleep(500);
  const shot = await send("Page.captureScreenshot", { format: "png", fromSurface: true });
  writeFileSync(join(out, file), Buffer.from(shot.result.data, "base64"));
  console.log("wrote", file);
}
ws.close();
proc.kill();
process.exit(0);
