import type { Localized } from "@/i18n";

export type TourPack = {
  id: string;
  days: number;
  stops: number;
  price: number;
  emoji: string;
  title: Localized;
  description: Localized;
};

export const tourPacks: TourPack[] = [
  {
    id: "old-tbilisi-3",
    days: 3,
    stops: 12,
    price: 19,
    emoji: "🏛️",
    title: { ka: "ძველი თბილისი 3 დღეში", en: "Old Tbilisi in 3 days" },
    description: {
      ka: "აბანოთუბანი, ნარიყალა, სოლოლაკის ეზოები და მეტეხის კლდე.",
      en: "Abanotubani, Narikala, the Sololaki courtyards and the Metekhi cliff.",
    },
  },
  {
    id: "food-5",
    days: 5,
    stops: 20,
    price: 29,
    emoji: "🍷",
    title: { ka: "გემოების მარშრუტი", en: "The taste route" },
    description: {
      ka: "ბაზრები, საფუნთუშეები, მარნები და ღამის სამზარეულო.",
      en: "Markets, bakeries, wine cellars and late-night kitchens.",
    },
  },
  {
    id: "full-7",
    days: 7,
    stops: 31,
    price: 45,
    emoji: "🌆",
    title: { ka: "მთელი ქალაქი 7 დღეში", en: "The whole city in 7 days" },
    description: {
      ka: "ყველა რაიონი, ბალკონებიდან ლისის ტბამდე, დღეების მიხედვით დალაგებული.",
      en: "Every district, from balconies to Lisi Lake, organised day by day.",
    },
  },
];

export const cataloguePrice = 59;
