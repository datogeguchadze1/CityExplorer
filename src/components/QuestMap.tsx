import { useEffect, useRef } from "react";
import * as maplibregl from "maplibre-gl";
import type { Map as MLMap } from "maplibre-gl";
import "maplibre-gl/dist/maplibre-gl.css";
import type { Quest } from "@/data/quests";
import type { District } from "@/data/districts";

type Props = {
  district: District;
  quests: Quest[];
  completed: string[];
  onSelect: (quest: Quest) => void;
};

const diffColor: Record<string, string> = {
  easy: "var(--easy)",
  medium: "var(--medium)",
  hard: "var(--hard)",
};

export default function QuestMap({ district, quests, completed, onSelect }: Props) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const mapRef = useRef<MLMap | null>(null);
  const markersRef = useRef<maplibregl.Marker[]>([]);

  useEffect(() => {
    if (!containerRef.current || mapRef.current) return;
    const map = new maplibregl.Map({
      container: containerRef.current,
      style: {
        version: 8,
        sources: {
          osm: {
            type: "raster",
            tiles: ["https://tile.openstreetmap.org/{z}/{x}/{y}.png"],
            tileSize: 256,
            attribution: "© OpenStreetMap",
          },
        },
        layers: [{ id: "osm", type: "raster", source: "osm" }],
      },
      center: district.center,
      zoom: 12.4,
      attributionControl: false,
    });
    map.addControl(new maplibregl.NavigationControl({ showCompass: false }), "bottom-right");
    mapRef.current = map;
    return () => {
      map.remove();
      mapRef.current = null;
    };
  }, [district.center]);

  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;
    map.easeTo({ center: district.center, zoom: 12.4, duration: 800 });
  }, [district]);

  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;

    markersRef.current.forEach((m) => m.remove());
    markersRef.current = [];

    const you = document.createElement("div");
    you.className = "cq-you";
    markersRef.current.push(
      new maplibregl.Marker({ element: you }).setLngLat(district.center).addTo(map),
    );

    quests.forEach((quest) => {
      const el = document.createElement("button");
      const done = completed.includes(quest.id);
      el.className = `cq-pin${done ? " cq-pin-done" : ""}`;
      el.style.setProperty("--pin", diffColor[quest.difficulty]!);
      el.textContent = done ? "✓" : String(quest.points);
      el.setAttribute("aria-label", quest.title.en);
      el.addEventListener("click", (e) => {
        e.stopPropagation();
        onSelect(quest);
      });
      markersRef.current.push(
        new maplibregl.Marker({ element: el }).setLngLat(quest.coord).addTo(map),
      );
    });
  }, [quests, completed, district, onSelect]);

  return <div ref={containerRef} className="h-full w-full" />;
}
