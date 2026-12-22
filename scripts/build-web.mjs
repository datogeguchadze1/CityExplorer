// Builds the website as a static single-page app and copies it into the API project (backend/Lantern.Api/wwwroot),
// so one `dotnet publish` produces the whole product. Used by CI and by `npm run build:web`.
// With --no-copy (npm run build:vercel) it only builds .output/public, which Vercel serves; vercel.json forwards /api to the API.
//
//   VITE_API_URL   where the app finds the API. Empty (the default here) means "the same address the website is on",
//                  which is how it runs in production. Set it to build a copy that talks to another address.
import { spawnSync } from "node:child_process";
import { cpSync, existsSync, mkdirSync, rmSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
// NITRO_PRESET: Nitro detects Vercel and would switch to its server-function output; the static files in
// .output/public are all we want, everywhere.
const env = {
  ...process.env,
  SPA_BUILD: "1",
  NITRO_PRESET: "node",
  VITE_API_URL: process.env.VITE_API_URL ?? "",
};

const build = spawnSync("npx", ["vite", "build"], {
  cwd: root,
  env,
  stdio: "inherit",
  shell: true,
});
if (build.status !== 0) process.exit(build.status ?? 1);

const from = join(root, ".output", "public");
const copy = !process.argv.includes("--no-copy");
const to = join(root, "backend", "Lantern.Api", "wwwroot");
if (!existsSync(join(from, "_shell.html"))) {
  console.error("The build did not produce .output/public/_shell.html");
  process.exit(1);
}
if (!copy) {
  console.log(`Website built in ${from}`);
  process.exit(0);
}
rmSync(to, { recursive: true, force: true });
mkdirSync(to, { recursive: true });
cpSync(from, to, { recursive: true });
console.log(`Website copied to ${to}`);
