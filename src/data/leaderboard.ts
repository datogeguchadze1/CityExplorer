export type Player = {
  id: string;
  name: string;
  avatar: string;
  cityId: string;
  points: number;
  weekPoints: number;
  streak: number;
};

export const players: Player[] = [
  {
    id: "p1",
    name: "Nino B.",
    avatar: "🦊",
    cityId: "tbilisi",
    points: 412,
    weekPoints: 38,
    streak: 21,
  },
  {
    id: "p2",
    name: "Giorgi M.",
    avatar: "🐺",
    cityId: "tbilisi",
    points: 388,
    weekPoints: 44,
    streak: 12,
  },
  {
    id: "p3",
    name: "Ana K.",
    avatar: "🦉",
    cityId: "batumi",
    points: 361,
    weekPoints: 31,
    streak: 9,
  },
  {
    id: "p4",
    name: "Lasha T.",
    avatar: "🐻",
    cityId: "tbilisi",
    points: 344,
    weekPoints: 27,
    streak: 16,
  },
  {
    id: "p5",
    name: "Mariam J.",
    avatar: "🦌",
    cityId: "rustavi",
    points: 318,
    weekPoints: 40,
    streak: 7,
  },
  {
    id: "p6",
    name: "Dato G.",
    avatar: "🐯",
    cityId: "batumi",
    points: 296,
    weekPoints: 22,
    streak: 4,
  },
  {
    id: "p7",
    name: "Tea S.",
    avatar: "🦅",
    cityId: "tbilisi",
    points: 271,
    weekPoints: 19,
    streak: 11,
  },
  {
    id: "p8",
    name: "Saba L.",
    avatar: "🐸",
    cityId: "rustavi",
    points: 244,
    weekPoints: 25,
    streak: 3,
  },
  {
    id: "p9",
    name: "Elene V.",
    avatar: "🦋",
    cityId: "batumi",
    points: 219,
    weekPoints: 14,
    streak: 6,
  },
  {
    id: "p10",
    name: "Irakli P.",
    avatar: "🐢",
    cityId: "tbilisi",
    points: 187,
    weekPoints: 17,
    streak: 2,
  },
  {
    id: "p11",
    name: "Keti N.",
    avatar: "🐬",
    cityId: "rustavi",
    points: 164,
    weekPoints: 12,
    streak: 5,
  },
  {
    id: "p12",
    name: "Zura Kh.",
    avatar: "🦜",
    cityId: "batumi",
    points: 132,
    weekPoints: 9,
    streak: 1,
  },
];

export const prizes = [
  { rank: 1, ka: "ვახშამი ორისთვის + 500₾ ვაუჩერი", en: "Dinner for two + 500₾ voucher" },
  { rank: 2, ka: "საბაგიროს სეზონური ბარათი", en: "Seasonal cable-car pass" },
  { rank: 3, ka: "ქალაქის მერჩი + ყავა თვეში", en: "City merch + a month of coffee" },
];

export const seasonEndsAt = new Date(Date.UTC(2026, 10, 30, 20, 0, 0));
