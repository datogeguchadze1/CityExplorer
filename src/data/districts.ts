import type { Localized } from "@/i18n";

export type District = {
  id: string;
  name: Localized;
  center: [number, number]; // [lng, lat]
};

export const districts: District[] = [
  { id: "vake", name: { ka: "ვაკე", en: "Vake" }, center: [44.7422, 41.7093] },
  { id: "saburtalo", name: { ka: "საბურთალო", en: "Saburtalo" }, center: [44.7551, 41.7259] },
  { id: "sololaki", name: { ka: "სოლოლაკი", en: "Sololaki" }, center: [44.8016, 41.6905] },
  { id: "avlabari", name: { ka: "ავლაბარი", en: "Avlabari" }, center: [44.8155, 41.6926] },
  { id: "chugureti", name: { ka: "ჩუღურეთი", en: "Chugureti" }, center: [44.8043, 41.7048] },
];

export const getDistrict = (id: string) =>
  districts.find((d) => d.id === id) ?? districts[0]!;
