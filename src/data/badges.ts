import type { Localized } from "@/i18n";

export type Badge = {
  id: string;
  icon: string;
  name: Localized;
  description: Localized;
  requiredPoints: number;
};

export const badges: Badge[] = [
  {
    id: "first-step",
    icon: "👣",
    name: { ka: "პირველი ნაბიჯი", en: "First step" },
    description: { ka: "შეასრულე პირველი დავალება", en: "Complete your first quest" },
    requiredPoints: 1,
  },
  {
    id: "explorer",
    icon: "🧭",
    name: { ka: "მაძიებელი", en: "Explorer" },
    description: { ka: "დააგროვე 3 ქულა", en: "Collect 3 points" },
    requiredPoints: 3,
  },
  {
    id: "district-king",
    icon: "👑",
    name: { ka: "რაიონის მეფე", en: "District king" },
    description: { ka: "დააგროვე 6 ქულა", en: "Collect 6 points" },
    requiredPoints: 6,
  },
  {
    id: "night-owl",
    icon: "🦉",
    name: { ka: "ღამის ფრინველი", en: "Night owl" },
    description: { ka: "დააგროვე 10 ქულა", en: "Collect 10 points" },
    requiredPoints: 10,
  },
  {
    id: "mountain",
    icon: "⛰️",
    name: { ka: "მთის გამტანი", en: "Hill climber" },
    description: { ka: "დააგროვე 15 ქულა", en: "Collect 15 points" },
    requiredPoints: 15,
  },
  {
    id: "legend",
    icon: "🏆",
    name: { ka: "თბილისის ლეგენდა", en: "Tbilisi legend" },
    description: { ka: "დააგროვე 24 ქულა", en: "Collect 24 points" },
    requiredPoints: 24,
  },
];
