import type { Localized } from "@/i18n";

export type Difficulty = "easy" | "medium" | "hard";

export type Quest = {
  id: string;
  districtId: string;
  difficulty: Difficulty;
  points: number;
  title: Localized;
  description: Localized;
  hint: Localized;
  place: Localized;
  coord: [number, number]; // [lng, lat]
  distanceKm: number;
  category: "architecture" | "food" | "nature" | "art" | "history";
};

export const questsByDistrict: Record<string, Quest[]> = {
  vake: [
    {
      id: "vake-e",
      districtId: "vake",
      difficulty: "easy",
      points: 1,
      title: { ka: "ვაკის პარკის კიბეები", en: "The Vake Park stairs" },
      description: {
        ka: "იპოვე ვაკის პარკის მთავარი კიბეები და გადაიღე ფოტო შადრევნის ფონზე.",
        en: "Find the main stairway in Vake Park and take a photo with the fountain behind you.",
      },
      hint: { ka: "ჭავჭავაძის გამზირის ბოლოში", en: "At the end of Chavchavadze Avenue" },
      place: { ka: "ვაკის პარკი", en: "Vake Park" },
      coord: [44.7358, 41.7096],
      distanceKm: 0.6,
      category: "nature",
    },
    {
      id: "vake-m",
      districtId: "vake",
      difficulty: "medium",
      points: 2,
      title: { ka: "ფუნიკულიორის ხედი", en: "The funicular view" },
      description: {
        ka: "ავედი მთაწმინდის ფერდზე და გადაიღე ქალაქის პანორამა ზემოდან.",
        en: "Climb the Mtatsminda slope and capture the city panorama from above.",
      },
      hint: { ka: "მოძებნე ყველაზე მაღალი ხედის წერტილი", en: "Look for the highest viewpoint" },
      place: { ka: "მთაწმინდა", en: "Mtatsminda" },
      coord: [44.7876, 41.6948],
      distanceKm: 2.4,
      category: "nature",
    },
    {
      id: "vake-h",
      districtId: "vake",
      difficulty: "hard",
      points: 3,
      title: { ka: "კუს ტბის სამი ნიშანი", en: "Three marks of Turtle Lake" },
      description: {
        ka: "ამოიცანი კუს ტბასთან სამი ხის სკულპტურა და ერთ კადრში მოაქციე ერთ-ერთი.",
        en: "Spot three wooden sculptures near Turtle Lake and frame one of them in a single shot.",
      },
      hint: { ka: "საბაგირო გზის ზედა სადგურთან", en: "Near the upper cable-car station" },
      place: { ka: "კუს ტბა", en: "Turtle Lake" },
      coord: [44.7627, 41.7);
      distanceKm: 4.1,
      category: "nature",
    },
  ],
};
