import { useCallback, useEffect, useRef } from "react";
import * as maplibregl from "maplibre-gl";
import type { GeoJSONSource, Map as MLMap } from "maplibre-gl";
import type { FeatureCollection } from "geojson";
import "maplibre-gl/dist/maplibre-gl.css";
import workerUrl from "maplibre-gl/dist/maplibre-gl-worker.mjs?worker&url";
import { LocateFixed, Scan } from "lucide-react";
import type { Quest } from "@/data/quests";
import { darkCityStyle } from "@/lib/mapStyle";
import { useI18n } from "@/i18n";

type Props = {
  center: [number, number];
  quests: Quest[];
  completed: string[];
  selectedId?: string | null;
  onSelect: (quest: Quest) => void;
};

const diffColor: Record<string, string> = {
  easy: "var(--easy)",
  medium: "var(--medium)",
  hard: "var(--hard)",
};

const ROUTE_SOURCE = "quest-route";
const EMPTY_ROUTE: FeatureCollection = { type: "FeatureCollection", features: [] };

maplibregl.setWorkerUrl(workerUrl);

function routeFeature(coords: number[][], fallback: boolean): FeatureCollection {
  return {
    type: "FeatureCollection",
    features: [
      {
        type: "Feature",
        properties: { fallback },
        geometry: { type: "LineString", coordinates: coords },
      },
    ],
  };
}

/** Frame a set of points while keeping the 3D tilt. Never zooms out past the zoom where buildings vanish. */
function frame(
  map: MLMap,
  points: [number, number][],
  opts: { pitch: number; maxZoom: number; minZoom?: number; duration?: number },
) {
  const first = points[0]!;
  const bounds = new maplibregl.LngLatBounds(first, first);
  points.forEach((p) => bounds.extend(p));
  const cam = map.cameraForBounds(bounds, {
    padding: { top: 90, bottom: 90, left: 40, right: 40 },
    maxZoom: opts.maxZoom,
  });
  map.easeTo({
    center: cam?.center ?? first,
    zoom: Math.max(opts.minZoom ?? 12.8, cam?.zoom ?? opts.maxZoom),
    pitch: opts.pitch,
    bearing: -20,
    duration: opts.duration ?? 1000,
  });
}

export default function QuestMap({ center, quests, completed, selectedId, onSelect }: Props) {
  const { t } = useI18n();
  const containerRef = useRef<HTMLDivElement | null>(null);
  const mapRef = useRef<MLMap | null>(null);
  const markersRef = useRef<maplibregl.Marker[]>([]);
  const markerEls = useRef<Map<string, HTMLElement[]>>(new Map());
  const selectedRef = useRef<string | null>(selectedId ?? null);
  selectedRef.current = selectedId ?? null;

  useEffect(() => {
    if (!containerRef.current || mapRef.current) return;
    const map = new maplibregl.Map({
      container: containerRef.current,
      style: darkCityStyle,
      center,
      zoom: 15,
      pitch: 62,
      bearing: -20,
      maxPitch: 78,
      attributionControl: { compact: true },
    });
    map.addControl(new maplibregl.NavigationControl({ showCompass: false }), "bottom-right");
    map.on("load", () => {
      map.setTerrain({ source: "dem", exaggeration: 1.3 });
      map.setLight({
        anchor: "viewport",
        color: "#ffd9a8",
        intensity: 0.38,
        position: [1.4, 200, 40],
      });

      // Glowing route to the selected quest.
      map.addSource(ROUTE_SOURCE, { type: "geojson", data: EMPTY_ROUTE });
      map.addLayer({
        id: "route-glow",
        type: "line",
        source: ROUTE_SOURCE,
        layout: { "line-join": "round", "line-cap": "round" },
        paint: { "line-color": "#ff7a66", "line-width": 12, "line-blur": 8, "line-opacity": 0.55 },
      });
      map.addLayer({
        id: "route-line",
        type: "line",
        source: ROUTE_SOURCE,
        filter: ["!", ["get", "fallback"]],
        layout: { "line-join": "round", "line-cap": "round" },
        paint: { "line-color": "#ffd2c9", "line-width": 3.5 },
      });
      // Dots are symbols, so unlike the ground-level line they are never hidden behind buildings.
      map.addLayer({
        id: "route-dots",
        type: "symbol",
        source: ROUTE_SOURCE,
        layout: {
          "symbol-placement": "line",
          "symbol-spacing": 16,
          "text-field": "•",
          "text-font": ["Noto Sans Regular"],
          "text-size": 30,
          "text-allow-overlap": true,
          "text-ignore-placement": true,
          "text-pitch-alignment": "viewport",
          "text-rotation-alignment": "viewport",
        },
        paint: {
          "text-color": "#ff7a66",
          "text-halo-color": "#1e2230",
          "text-halo-width": 1.2,
        },
      });
      map.addLayer({
        id: "route-dash",
        type: "line",
        source: ROUTE_SOURCE,
        filter: ["get", "fallback"],
        layout: { "line-join": "round" },
        paint: { "line-color": "#ffd2c9", "line-width": 3, "line-dasharray": [1.5, 2] },
      });
    });
    mapRef.current = map;
    return () => {
      map.remove();
      mapRef.current = null;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Start every session looking at the player, tilted over the 3D city.
  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;
    map.easeTo({ center, zoom: 14.0, pitch: 58, bearing: -20, duration: 1200 });
  }, [center]);

  // Markers: floating pin + stem, and a pulsing ring flat on the ground.
  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;

    markersRef.current.forEach((m) => m.remove());
    markersRef.current = [];
    markerEls.current = new Map();

    const you = document.createElement("div");
    you.className = "cq-you";
    markersRef.current.push(new maplibregl.Marker({ element: you }).setLngLat(center).addTo(map));

    quests.forEach((quest) => {
      const done = completed.includes(quest.id);
      const color = diffColor[quest.difficulty]!;
      const stateClass = `${done ? " cq-done" : ""}${selectedRef.current === quest.id ? " cq-selected" : ""}`;

      const ring = document.createElement("div");
      ring.className = `cq-ground${stateClass}`;
      ring.style.setProperty("--pin", color);
      ring.appendChild(document.createElement("span"));

      const wrap = document.createElement("div");
      wrap.className = `cq-marker${stateClass}`;
      wrap.style.setProperty("--pin", color);
      const pin = document.createElement("button");
      pin.className = "cq-pin";
      pin.textContent = done ? "✓" : String(quest.points);
      pin.setAttribute("aria-label", quest.title.en);
      pin.addEventListener("click", (e) => {
        e.stopPropagation();
        onSelect(quest);
      });
      const stem = document.createElement("div");
      stem.className = "cq-stem";
      wrap.append(pin, stem);

      markerEls.current.set(quest.id, [ring, wrap]);
      markersRef.current.push(
        new maplibregl.Marker({ element: ring, pitchAlignment: "map", rotationAlignment: "map" })
          .setLngLat(quest.coord)
          .addTo(map),
        new maplibregl.Marker({ element: wrap, anchor: "bottom" })
          .setLngLat(quest.coord)
          .addTo(map),
      );
    });
  }, [quests, completed, center, onSelect]);

  // Frame the player and the selected quest (from a pin tap or the quest list).
  const latest = useRef({ center, quests });
  latest.current = { center, quests };
  useEffect(() => {
    const map = mapRef.current;
    if (!map || !selectedId) return;
    const quest = latest.current.quests.find((q) => q.id === selectedId);
    if (quest) frame(map, [latest.current.center, quest.coord], { pitch: 60, maxZoom: 16 });
  }, [selectedId]);

  // Highlight the selected quest's marker.
  useEffect(() => {
    markerEls.current.forEach((els, id) =>
      els.forEach((el) => el.classList.toggle("cq-selected", id === selectedId)),
    );
  }, [selectedId, quests, completed, center]);

  // Draw the walking route from the player to the selected quest.
  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;
    const quest = quests.find((q) => q.id === selectedId);
    let stale = false;
    const ctrl = new AbortController();
    const timer = setTimeout(() => ctrl.abort(), 6000);

    const setRoute = (data: FeatureCollection) => {
      if (stale) return;
      (map.getSource(ROUTE_SOURCE) as GeoJSONSource | undefined)?.setData(data);
    };
    const run = () => {
      if (!quest || completed.includes(quest.id)) return setRoute(EMPTY_ROUTE);
      const straight = [center, quest.coord];
      setRoute(routeFeature(straight, true)); // instant dashed line, replaced by the real route
      const url =
        "https://routing.openstreetmap.de/routed-foot/route/v1/foot/" +
        `${center[0]},${center[1]};${quest.coord[0]},${quest.coord[1]}?overview=full&geometries=geojson`;
      fetch(url, { signal: ctrl.signal })
        .then(
          (r) => r.json() as Promise<{ routes?: { geometry?: { coordinates?: number[][] } }[] }>,
        )
        .then((json) => {
          const coords = json.routes?.[0]?.geometry?.coordinates;
          if (coords && coords.length > 1) setRoute(routeFeature(coords, false));
        })
        .catch(() => {
          /* keep the dashed straight line */
        })
        .finally(() => clearTimeout(timer));
    };

    if (map.getSource(ROUTE_SOURCE)) run();
    else map.once("load", run);

    return () => {
      stale = true;
      ctrl.abort();
      clearTimeout(timer);
    };
  }, [selectedId, quests, completed, center]);

  const recenter = useCallback(() => {
    mapRef.current?.easeTo({ center, zoom: 15, pitch: 58, bearing: -20, duration: 900 });
  }, [center]);

  const showAll = useCallback(() => {
    const map = mapRef.current;
    if (!map) return;
    frame(map, [center, ...quests.map((q) => q.coord)], { pitch: 45, maxZoom: 15, duration: 1100 });
  }, [center, quests]);

  const btn =
    "pointer-events-auto grid size-11 place-items-center rounded-xl border border-border bg-card/90 text-foreground shadow-[var(--shadow-card)] backdrop-blur transition-colors hover:bg-secondary";

  return (
    <div className="relative h-full w-full">
      <div ref={containerRef} className="h-full w-full" />
      <div className="pointer-events-none absolute right-2.5 bottom-[142px] flex flex-col gap-2">
        <button type="button" className={btn} aria-label={t("map.recenter")} onClick={recenter}>
          <LocateFixed className="size-5" />
        </button>
        <button type="button" className={btn} aria-label={t("map.showAll")} onClick={showAll}>
          <Scan className="size-5" />
        </button>
      </div>
    </div>
  );
}
