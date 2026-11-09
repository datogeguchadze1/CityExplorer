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
      coord: [44.7627, 41.7203],
      distanceKm: 4.1,
      category: "nature",
    },
  ],
  saburtalo: [
    {
      id: "sab-e",
      districtId: "saburtalo",
      difficulty: "easy",
      points: 1,
      title: { ka: "ყვავილების ბაზრობა", en: "The flower market" },
      description: {
        ka: "იპოვე საბურთალოს ყვავილების რიგი და გადაიღე ერთი თაიგული ახლო კადრით.",
        en: "Find Saburtalo's flower row and shoot one bouquet up close.",
      },
      hint: { ka: "მეტროსთან, გამზირის მხარეს", en: "By the metro, avenue side" },
      place: { ka: "დელისი", en: "Delisi" },
      coord: [44.7462, 41.7288],
      distanceKm: 0.8,
      category: "food",
    },
    {
      id: "sab-m",
      districtId: "saburtalo",
      difficulty: "medium",
      points: 2,
      title: { ka: "მოზაიკის კედელი", en: "The mosaic wall" },
      description: {
        ka: "საბჭოთა დროის მოზაიკა კორპუსის ბოლოზე — იპოვე და დააფიქსირე მთლიანად.",
        en: "A Soviet-era mosaic on a building's end wall — find it and capture it whole.",
      },
      hint: { ka: "ვაჟა-ფშაველას ბოლო კვარტალები", en: "Last blocks of Vazha-Pshavela" },
      place: { ka: "ვაჟა-ფშაველა", en: "Vazha-Pshavela" },
      coord: [44.7593, 41.7332],
      distanceKm: 1.9,
      category: "art",
    },
    {
      id: "sab-h",
      districtId: "saburtalo",
      difficulty: "hard",
      points: 3,
      title: { ka: "ლისის ტბის განთიადი", en: "Lisi Lake at first light" },
      description: {
        ka: "მიაღწიე ლისის ტბას და გადაიღე წყლის ზედაპირი ჰორიზონტთან ერთად.",
        en: "Reach Lisi Lake and photograph the water surface together with the horizon.",
      },
      hint: { ka: "ტბის ჩრდილოეთი სავალი ბილიკი", en: "The northern lakeside trail" },
      place: { ka: "ლისის ტბა", en: "Lisi Lake" },
      coord: [44.7213, 41.7529],
      distanceKm: 5.3,
      category: "nature",
    },
  ],
  sololaki: [
    {
      id: "sol-e",
      districtId: "sololaki",
      difficulty: "easy",
      points: 1,
      title: { ka: "ფარდაგივით კარი", en: "A door like a carpet" },
      description: {
        ka: "სოლოლაკის ძველ სადარბაზოებს მოხატული კარები აქვს — იპოვე ერთი და გადაიღე.",
        en: "Sololaki's old entrances hide painted doors — find one and shoot it.",
      },
      hint: { ka: "ლადო ასათიანის ქუჩა", en: "Lado Asatiani street" },
      place: { ka: "სოლოლაკი", en: "Sololaki" },
      coord: [44.7999, 41.6896],
      distanceKm: 0.4,
      category: "architecture",
    },
    {
      id: "sol-m",
      districtId: "sololaki",
      difficulty: "medium",
      points: 2,
      title: { ka: "აბანოების ორთქლი", en: "Steam over the baths" },
      description: {
        ka: "აბანოთუბნის გუმბათები ზემოდან — იპოვე წერტილი, საიდანაც სამი გუმბათი ჩანს.",
        en: "The domes of Abanotubani — find a spot where three domes fit in one frame.",
      },
      hint: { ka: "ბოტანიკურის ხიდისკენ ასვლა", en: "Walk up toward the Botanical bridge" },
      place: { ka: "აბანოთუბანი", en: "Abanotubani" },
      coord: [44.8096, 41.6889],
      distanceKm: 1.2,
      category: "history",
    },
    {
      id: "sol-h",
      districtId: "sololaki",
      difficulty: "hard",
      points: 3,
      title: { ka: "ნარიყალას კედელი", en: "The Narikala wall" },
      description: {
        ka: "ავედი ნარიყალაზე ფეხით და გადაიღე ციხის კედელი ქალაქის ფონზე.",
        en: "Hike up to Narikala and photograph the fortress wall against the city.",
      },
      hint: { ka: "ბეთლემის კიბეებით", en: "Take the Betlemi stairs" },
      place: { ka: "ნარიყალა", en: "Narikala" },
      coord: [44.8088, 41.6877],
      distanceKm: 3.2,
      category: "history",
    },
  ],
  avlabari: [
    {
      id: "avl-e",
      districtId: "avlabari",
      difficulty: "easy",
      points: 1,
      title: { ka: "სამების ზარები", en: "Bells of Sameba" },
      description: {
        ka: "გადაიღე სამების ტაძრის სამრეკლო ქვემოდან ზემოთ კუთხით.",
        en: "Shoot the Sameba bell tower from a low upward angle.",
      },
      hint: { ka: "ტაძრის აღმოსავლეთი შესასვლელი", en: "Eastern entrance of the cathedral" },
      place: { ka: "სამება", en: "Sameba" },
      coord: [44.8187, 41.6975],
      distanceKm: 0.7,
      category: "architecture",
    },
    {
      id: "avl-m",
      districtId: "avlabari",
      difficulty: "medium",
      points: 2,
      title: { ka: "მეტეხის კლდე", en: "The Metekhi cliff" },
      description: {
        ka: "იპოვე წერტილი, სადაც მეტეხის ეკლესია და მტკვარი ერთად ჩანს.",
        en: "Find the spot where Metekhi church and the Mtkvari river share the frame.",
      },
      hint: { ka: "მშვიდობის ხიდის მხრიდან", en: "From the Peace Bridge side" },
      place: { ka: "მეტეხი", en: "Metekhi" },
      coord: [44.8113, 41.6893],
      distanceKm: 1.5,
      category: "history",
    },
    {
      id: "avl-h",
      districtId: "avlabari",
      difficulty: "hard",
      points: 3,
      title: { ka: "ქრონიკის სვეტები", en: "Pillars of the Chronicle" },
      description: {
        ka: "მიაღწიე საქართველოს ქრონიკის მონუმენტს და გადაიღე სვეტები ქვემოდან.",
        en: "Reach the Chronicle of Georgia and shoot the pillars from below.",
      },
      hint: { ka: "თბილისის ზღვასთან", en: "By the Tbilisi Sea" },
      place: { ka: "ქრონიკა", en: "Chronicle" },
      coord: [44.8073, 41.7833],
      distanceKm: 8.6,
      category: "art",
    },
  ],
  chugureti: [
    {
      id: "chu-e",
      districtId: "chugureti",
      difficulty: "easy",
      points: 1,
      title: { ka: "აგმაშენებლის აივნები", en: "Agmashenebeli balconies" },
      description: {
        ka: "გადაიღე აღმაშენებლის გამზირის აღდგენილი ფასადი აივნებით.",
        en: "Capture a restored facade with balconies on Agmashenebeli Avenue.",
      },
      hint: { ka: "საფეხმავლო მონაკვეთი", en: "The pedestrian stretch" },
      place: { ka: "აღმაშენებლის გამზირი", en: "Agmashenebeli Ave" },
      coord: [44.8022, 41.7062],
      distanceKm: 0.5,
      category: "architecture",
    },
    {
      id: "chu-m",
      districtId: "chugureti",
      difficulty: "medium",
      points: 2,
      title: { ka: "მარჯანიშვილის სცენა", en: "Marjanishvili stage" },
      description: {
        ka: "იპოვე თეატრის შესასვლელი და გადაიღე აფიშა ფასადთან ერთად.",
        en: "Find the theatre entrance and shoot a poster together with the facade.",
      },
      hint: { ka: "მარჯანიშვილის მოედანი", en: "Marjanishvili square" },
      place: { ka: "მარჯანიშვილი", en: "Marjanishvili" },
      coord: [44.7971, 41.7093],
      distanceKm: 1.1,
      category: "art",
    },
    {
      id: "chu-h",
      districtId: "chugureti",
      difficulty: "hard",
      points: 3,
      title: { ka: "დედაენის ბაღის ხედი", en: "View from Dedaena" },
      description: {
        ka: "გადაიღე მტკვრის ორივე ნაპირი ერთი კადრით დედაენის ბაღიდან.",
        en: "Frame both banks of the Mtkvari in one shot from Dedaena park.",
      },
      hint: { ka: "მდინარის პირას, ხიდის ქვემოთ", en: "Riverside, below the bridge" },
      place: { ka: "დედაენის ბაღი", en: "Dedaena Park" },
      coord: [44.8058, 41.6941],
      distanceKm: 3.4,
      category: "nature",
    },
  ],
};

export const getQuests = (districtId: string): Quest[] =>
  questsByDistrict[districtId] ?? questsByDistrict["vake"]!;

export const allQuests: Quest[] = Object.values(questsByDistrict).flat();

export const difficultyOrder: Difficulty[] = ["easy", "medium", "hard"];

// ---- Location-based daily quests -------------------------------------------

type QuestTemplate = {
  key: string;
  title: Localized;
  description: Localized;
  hint: Localized;
  category: Quest["category"];
};

const templates: QuestTemplate[] = [
  {
    key: "door",
    title: { ka: "მოხატული კარი", en: "A painted door" },
    description: {
      ka: "იპოვე ძველი სადარბაზოს მოჩუქურთმებული ან მოხატული კარი და გადაიღე ახლო კადრით.",
      en: "Find an old carved or painted entrance door nearby and shoot it up close.",
    },
    hint: {
      ka: "ეძებე ეზოებში, მთავარი ქუჩიდან ჩაუხვიე",
      en: "Turn off the main street into a courtyard",
    },
    category: "architecture",
  },
  {
    key: "balcony",
    title: { ka: "ხის აივანი", en: "A wooden balcony" },
    description: {
      ka: "დააფიქსირე თბილისური ხის აივანი ისე, რომ მთლიანად მოთავსდეს კადრში.",
      en: "Capture a Tbilisi wooden balcony so it fits fully in the frame.",
    },
    hint: { ka: "ძველ კორპუსებს შეხედე ზემოთ", en: "Look up at the older buildings" },
    category: "architecture",
  },
  {
    key: "bakery",
    title: { ka: "თონის პური", en: "Bread from the tone" },
    description: {
      ka: "იპოვე უახლოესი თონე და გადაიღე ახლად გამომცხვარი პური.",
      en: "Find the nearest bakery and photograph a fresh-baked shoti.",
    },
    hint: { ka: "ეძებე ეზოს პატარა საცხობი", en: "Look for a small courtyard bakery" },
    category: "food",
  },
  {
    key: "cat",
    title: { ka: "უბნის კატა", en: "The neighbourhood cat" },
    description: {
      ka: "ამოიცანი უბნის კატა და გადაიღე ისე, რომ სახე ჩანდეს.",
      en: "Spot a street cat in the area and get a shot where its face is visible.",
    },
    hint: { ka: "ჩვეულებრივ მანქანების ჩრდილში", en: "Usually in the shade under parked cars" },
    category: "art",
  },
  {
    key: "mural",
    title: { ka: "კედლის ნახატი", en: "A wall mural" },
    description: {
      ka: "იპოვე ქუჩის ხელოვნება ან გრაფიტი და გადაიღე მთლიანად.",
      en: "Find street art or graffiti nearby and frame the whole piece.",
    },
    hint: { ka: "ხშირად ბოლო კედლებზეა", en: "Often on the blank end walls" },
    category: "art",
  },
  {
    key: "view",
    title: { ka: "უბნის ხედი", en: "The view over the roofs" },
    description: {
      ka: "ამოდი ყველაზე მაღალ წერტილამდე და გადაიღე სახურავების ხედი.",
      en: "Climb to the highest point around and shoot the rooftops.",
    },
    hint: { ka: "ეძებე კიბეები ან ფერდობი", en: "Look for stairs or a slope" },
    category: "nature",
  },
  {
    key: "tree",
    title: { ka: "უძველესი ხე", en: "The oldest tree" },
    description: {
      ka: "იპოვე ყველაზე მსხვილი ხე მიდამოში და გადაიღე ღეროსთან ერთად.",
      en: "Find the thickest tree around and photograph it including the trunk.",
    },
    hint: { ka: "სკვერებში ან ეზოებში", en: "In small squares or courtyards" },
    category: "nature",
  },
  {
    key: "plate",
    title: { ka: "ძველი ტაბლიჩკა", en: "An old street sign" },
    description: {
      ka: "იპოვე ძველი ემალის ტაბლიჩკა ქუჩის სახელით და გადაიღე.",
      en: "Find an old enamel street-name plate and photograph it.",
    },
    hint: { ka: "კუთხის შენობებზე", en: "On corner buildings" },
    category: "history",
  },
  {
    key: "fountain",
    title: { ka: "წყლის ონკანი", en: "A water tap" },
    description: {
      ka: "იპოვე საქალაქო შადრევანი ან სასმელი წყლის ონკანი და დააფიქსირე.",
      en: "Find a public fountain or drinking tap and capture it.",
    },
    hint: { ka: "სკვერის შუაგულში", en: "In the middle of a small park" },
    category: "history",
  },
  {
    key: "market",
    title: { ka: "ბაზრობის დახლი", en: "A market stall" },
    description: {
      ka: "გადაიღე ერთი დახლი უახლოეს ბაზრობაზე — ხილი, ყვავილი ან სანელებელი.",
      en: "Shoot one stall at the nearest market — fruit, flowers or spices.",
    },
    hint: { ka: "დილით ყველაზე ლამაზია", en: "Best light in the morning" },
    category: "food",
  },
  {
    key: "stairs",
    title: { ka: "დახვეული კიბე", en: "A spiral staircase" },
    description: {
      ka: "იპოვე ძველი სადარბაზოს დახვეული კიბე და გადაიღე ქვემოდან ზემოთ.",
      en: "Find an old spiral staircase and shoot it from below looking up.",
    },
    hint: { ka: "ღია სადარბაზოები ხშირად სოლოლაკის ტიპისაა", en: "Open entrances in older blocks" },
    category: "architecture",
  },
  {
    key: "sunset",
    title: { ka: "მზის ჩასვლა ხიდზე", en: "Sunset from a bridge" },
    description: {
      ka: "მიაღწიე უახლოეს ხიდს ან გადასასვლელს და გადაიღე საღამოს შუქი.",
      en: "Reach the nearest bridge or overpass and capture the evening light.",
    },
    hint: { ka: "ჩასვლამდე 30 წუთით ადრე", en: "Thirty minutes before sundown" },
    category: "nature",
  },
];

const plan: { difficulty: Difficulty; points: number; km: number }[] = [
  { difficulty: "easy", points: 1, km: 0.6 },
  { difficulty: "medium", points: 2, km: 1.8 },
  { difficulty: "hard", points: 3, km: 3.6 },
];

function hash(str: string) {
  let h = 2166136261;
  for (let i = 0; i < str.length; i++) {
    h ^= str.charCodeAt(i);
    h = Math.imul(h, 16777619);
  }
  return Math.abs(h);
}

export function dayKey(d = new Date()) {
  return `${d.getFullYear()}-${d.getMonth() + 1}-${d.getDate()}`;
}

/** Generates today's three quests around the player's own position. */
export function nearbyQuests(center: [number, number], seedKey = dayKey()): Quest[] {
  const geoSeed = `${center[0].toFixed(3)},${center[1].toFixed(3)}|${seedKey}`;
  const base = hash(geoSeed);
  const used = new Set<number>();

  return plan.map((cfg, i) => {
    let idx = (base + i * 7919) % templates.length;
    while (used.has(idx)) idx = (idx + 1) % templates.length;
    used.add(idx);
    const tpl = templates[idx]!;

    const bearing = ((hash(geoSeed + tpl.key) % 360) * Math.PI) / 180;
    const latOffset = (cfg.km / 111) * Math.cos(bearing);
    const lngOffset = (cfg.km / (111 * Math.cos((center[1] * Math.PI) / 180))) * Math.sin(bearing);

    return {
      id: `near-${seedKey}-${cfg.difficulty}-${tpl.key}`,
      districtId: "nearby",
      difficulty: cfg.difficulty,
      points: cfg.points,
      title: tpl.title,
      description: tpl.description,
      hint: tpl.hint,
      place: { ka: "შენს გარშემო", en: "Around you" },
      coord: [center[0] + lngOffset, center[1] + latOffset] as [number, number],
      distanceKm: cfg.km,
      category: tpl.category,
    };
  });
}
