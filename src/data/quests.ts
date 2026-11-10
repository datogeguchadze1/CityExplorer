import type { Localized } from "@/i18n";
import type { QuestDto } from "@/lib/api";

export type Difficulty = "easy" | "medium" | "hard";

/** One of the player's quests for today, as the screens use it. The server chooses them (see /api/quests/today). */
export type Quest = {
  id: string;
  difficulty: Difficulty;
  points: number;
  /** The real place's name. */
  title: Localized;
  description: Localized;
  hint: Localized;
  /** Same as the title; kept as its own field for the photo check's context. */
  place: Localized;
  coord: [number, number]; // [lng, lat]
  distanceKm: number;
  /** landmark, viewpoint, art, culture, history, nature, food, architecture or other */
  category: string;
  /** How close (meters) the player must be for a photo to count. */
  radiusMeters: number;
  /** What the server says; the app also tracks finished quests locally, see useProgress().completed. */
  status: "open" | "completed";
  source: "curated" | "osm";
};

export function questFromApi(q: QuestDto): Quest {
  return {
    id: q.id,
    difficulty: q.difficulty,
    points: q.points,
    title: q.place.title,
    description: q.place.description,
    hint: q.place.hint,
    place: q.place.title,
    coord: [q.place.lng, q.place.lat],
    distanceKm: Math.round(q.distanceMeters / 100) / 10,
    category: q.place.category,
    radiusMeters: q.place.radiusMeters,
    status: q.status,
    source: q.place.source,
  };
}
