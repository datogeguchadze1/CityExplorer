/* Lantern service worker: makes the app open fast and keep working (as far as it can) on a poor connection.
 *
 *  - The page itself ("the shell") is fetched from the network first, so a new version is picked up as soon as the phone is online;
 *    the last copy is used when it is not.
 *  - Files under /assets have a hash in their name, so once saved they never change: they are served from the saved copy.
 *  - The API (/api/...) is NEVER cached or touched: points, quests, photos and sign-in always go to the server.
 *
 * Bump VERSION when this file's behaviour changes; old caches are deleted on activation.
 */
const VERSION = "v1";
const SHELL_CACHE = `lantern-shell-${VERSION}`;
const ASSET_CACHE = `lantern-assets-${VERSION}`;
const STATIC = [
  "/favicon.svg",
  "/manifest.webmanifest",
  "/icons/icon-192.png",
  "/icons/icon-512.png",
  "/icons/apple-touch-icon.png",
];

self.addEventListener("install", (event) => {
  event.waitUntil(
    (async () => {
      const shellCache = await caches.open(SHELL_CACHE);
      const response = await fetch("/", { cache: "reload" });
      if (response.ok) {
        const html = await response.clone().text();
        await shellCache.put("/", response);
        // Save the scripts and styles the page refers to, so the very first offline start works too (best effort).
        const assets = [...new Set(html.match(/\/assets\/[^"'\s<>)]+/g) ?? [])];
        const assetCache = await caches.open(ASSET_CACHE);
        await Promise.allSettled(assets.map((url) => assetCache.add(url)));
      }
      await Promise.allSettled(STATIC.map((url) => shellCache.add(url)));
      await self.skipWaiting();
    })(),
  );
});

self.addEventListener("activate", (event) => {
  event.waitUntil(
    (async () => {
      const keep = new Set([SHELL_CACHE, ASSET_CACHE]);
      for (const name of await caches.keys()) {
        if (name.startsWith("lantern-") && !keep.has(name)) await caches.delete(name);
      }
      await self.clients.claim();
    })(),
  );
});

self.addEventListener("fetch", (event) => {
  const request = event.request;
  if (request.method !== "GET") return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return; // map tiles, fonts: left to the browser
  if (
    url.pathname.startsWith("/api/") ||
    url.pathname === "/health" ||
    url.pathname.startsWith("/health/")
  )
    return; // never cached

  // Pages: network first, last saved copy when offline.
  if (request.mode === "navigate") {
    event.respondWith(
      (async () => {
        try {
          const response = await fetch(request);
          const type = response.headers.get("content-type") ?? "";
          if (response.ok && type.includes("text/html")) {
            const cache = await caches.open(SHELL_CACHE);
            await cache.put("/", response.clone());
          }
          return response;
        } catch {
          const cached = await caches.match("/");
          return (
            cached ??
            new Response("Lantern is offline. Check your connection and try again.", {
              status: 503,
              headers: { "content-type": "text/plain; charset=utf-8" },
            })
          );
        }
      })(),
    );
    return;
  }

  // Hashed build files: saved copy first.
  if (url.pathname.startsWith("/assets/")) {
    event.respondWith(
      (async () => {
        const cached = await caches.match(request);
        if (cached) return cached;
        const response = await fetch(request);
        if (response.ok) (await caches.open(ASSET_CACHE)).put(request, response.clone());
        return response;
      })(),
    );
    return;
  }

  // Icons, favicon, manifest: saved copy right away, refreshed in the background.
  event.respondWith(
    (async () => {
      const cache = await caches.open(SHELL_CACHE);
      const cached = await cache.match(request);
      const refresh = fetch(request)
        .then((response) => {
          if (response.ok) cache.put(request, response.clone());
          return response;
        })
        .catch(() => undefined);
      return cached ?? (await refresh) ?? Response.error();
    })(),
  );
});
