import { useEffect, useRef } from "react";
import * as maplibregl from "maplibre-gl";
import type { Map as MLMap, Marker } from "maplibre-gl";
import "maplibre-gl/dist/maplibre-gl.css";
import workerUrl from "maplibre-gl/dist/maplibre-gl-worker.mjs?worker&url";
import { darkCityStyle } from "@/lib/mapStyle";

maplibregl.setWorkerUrl(workerUrl);

type Props = {
  /** Where the map starts when no point has been chosen yet: [lng, lat]. */
  fallbackCenter: [number, number];
  lat: number | null;
  lng: number | null;
  onChange: (lat: number, lng: number) => void;
};

/** A small map for admins: click (or drag the pin) to set a place's exact position. */
export default function PlacePicker({ fallbackCenter, lat, lng, onChange }: Props) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const mapRef = useRef<MLMap | null>(null);
  const markerRef = useRef<Marker | null>(null);
  const onChangeRef = useRef(onChange);
  onChangeRef.current = onChange;

  useEffect(() => {
    if (!containerRef.current || mapRef.current) return;
    const start: [number, number] = lat !== null && lng !== null ? [lng, lat] : fallbackCenter;
    const map = new maplibregl.Map({
      container: containerRef.current,
      style: darkCityStyle,
      center: start,
      zoom: 15.5,
      pitch: 0,
      attributionControl: { compact: true },
    });
    map.addControl(new maplibregl.NavigationControl({ showCompass: false }), "top-right");
    map.on("click", (e) => onChangeRef.current(e.lngLat.lat, e.lngLat.lng));
    mapRef.current = map;
    return () => {
      map.remove();
      mapRef.current = null;
      markerRef.current = null;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Keep the pin on the chosen point.
  useEffect(() => {
    const map = mapRef.current;
    if (!map || lat === null || lng === null) return;
    if (!markerRef.current) {
      const marker = new maplibregl.Marker({ draggable: true, color: "#ff7a66" })
        .setLngLat([lng, lat])
        .addTo(map);
      marker.on("dragend", () => {
        const p = marker.getLngLat();
        onChangeRef.current(p.lat, p.lng);
      });
      markerRef.current = marker;
    } else {
      markerRef.current.setLngLat([lng, lat]);
    }
    map.easeTo({ center: [lng, lat], duration: 300 });
  }, [lat, lng]);

  return (
    <div
      ref={containerRef}
      className="h-56 w-full overflow-hidden rounded-2xl border border-border"
    />
  );
}
