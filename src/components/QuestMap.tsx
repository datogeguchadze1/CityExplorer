import { useEffect, useRef } from "react";
import * as maplibregl from "maplibre-gl";
import type { Map as MLMap } from "maplibre-gl";
import "maplibre-gl/dist/maplibre-gl.css";
import workerUrl from "maplibre-gl/dist/maplibre-gl-worker.mjs?worker&url";
import type { Quest } from "@/data/quests";
import { darkCityStyle } from "@/lib/mapStyle";

type Props = {
  center: [number, number];
  quests: Quest[];
  completed: string[];
  onSelect: (quest: Quest) => void;
};

const diffColor: Record<string, string> = {
  easy: "var(--easy)",
  medium: "var(--medium)",
  hard: "var(--hard)",
};

maplibregl.setWorkerUrl(workerUrl);

export default function QuestMap({ center, quests, completed, onSelect }: Props) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const mapRef = useRef<MLMap | null>(null);
  const markersRef = useRef<maplibregl.Marker[]>([]);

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

  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;

    markersRef.current.forEach((m) => m.remove());
    markersRef.current = [];

    const you = document.createElement("div");
    you.className = "cq-you";
    markersRef.current.push(new maplibregl.Marker({ element: you }).setLngLat(center).addTo(map));

    quests.forEach((quest) => {
      const el = document.createElement("button");
      const done = completed.includes(quest.id);
      el.className = `cq-pin${done ? " cq-pin-done" : ""}`;
      el.style.setProperty("--pin", diffColor[quest.difficulty]!);
      el.textContent = done ? "✓" : String(quest.points);
      el.setAttribute("aria-label", quest.title.en);
      el.addEventListener("click", (e) => {
        e.stopPropagation();
        map.flyTo({ center: quest.coord, zoom: 16.2, pitch: 65, duration: 900 });
        onSelect(quest);
      });
      markersRef.current.push(
        new maplibregl.Marker({ element: el }).setLngLat(quest.coord).addTo(map),
      );
    });
  }, [quests, completed, center, onSelect]);

  return <div ref={containerRef} className="h-full w-full" />;
}
