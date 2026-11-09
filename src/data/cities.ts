import type { Localized } from "@/i18n";

export type City = {
  id: string;
  name: Localized;
  center: [number, number]; // [lng, lat]
};

export const cities: City[] = [
  { id: "tbilisi", name: { ka: "თბილისი", en: "Tbilisi" }, center: [44.793, 41.71] },
  { id: "rustavi", name: { ka: "რუსთავი", en: "Rustavi" }, center: [45.0, 41.55] },
  { id: "batumi", name: { ka: "ბათუმი", en: "Batumi" }, center: [41.6367, 41.6168] },
];

export const DEFAULT_CITY_ID = "tbilisi";

export const getCity = (id: string) => cities.find((c) => c.id === id) ?? cities[0]!;
