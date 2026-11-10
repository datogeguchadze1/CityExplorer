import { defineConfig, loadEnv } from "vite";
import { tanstackStart } from "@tanstack/react-start/plugin/vite";
import viteReact from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import tsConfigPaths from "vite-tsconfig-paths";
import { nitro } from "nitro/vite";

export default defineConfig(({ mode }) => {
  // Make server-side code (server functions) see .env values too.
  Object.assign(process.env, loadEnv(mode, process.cwd(), ""));

  return {
    plugins: [
      tsConfigPaths(),
      // SPA_BUILD=1 builds the static single-page app the API serves in production (and the phone app wraps later).
      tanstackStart({
        server: { entry: "server" },
        ...(process.env["SPA_BUILD"] ? { spa: { enabled: true } } : {}),
      }),
      viteReact(),
      tailwindcss(),
      nitro(),
    ],
  };
});
