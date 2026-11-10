import type { Localized } from "@/i18n";

export type City = {
  id: string;
  name: Localized;
  center: [number, number]; // [lng, lat]
};

export const cities: City[] = [
  { id: "tbilisi", name: { ka: "თბილისი", en: "Tbilisi" }, center: [44.793, 41.71] },
  // Only Tbilisi for now (same on the server, see Cities in backend/Lantern.Api/Domain/Rules.cs).
  // Rustavi: center [45.0, 41.55]. Batumi: center [41.6367, 41.6168]. Add them back in both places together.
];

export const DEFAULT_CITY_ID = "tbilisi";

export const getCity = (id: string) => cities.find((c) => c.id === id) ?? cities[0]!;
