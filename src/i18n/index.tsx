import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from "react";

export type Lang = "ka" | "en";

export type Localized = { ka: string; en: string };

const dict = {
  "app.name": { ka: "ქვესთი თბილისი", en: "Quest Tbilisi" },
  "app.tagline": { ka: "შენი ქალაქი — შენი თამაში", en: "Your city is the game" },

  "nav.map": { ka: "რუკა", en: "Map" },
  "nav.leaderboard": { ka: "ლიდერბორდი", en: "Leaderboard" },
  "nav.explorer": { ka: "ტურისტი", en: "Explorer" },
  "nav.profile": { ka: "პროფილი", en: "Profile" },

  "common.points": { ka: "ქულა", en: "pts" },
  "common.day": { ka: "დღე", en: "day" },
  "common.days": { ka: "დღე", en: "days" },
  "common.streak": { ka: "სტრიკი", en: "Streak" },
  "common.close": { ka: "დახურვა", en: "Close" },
  "common.district": { ka: "რაიონი", en: "District" },
  "common.done": { ka: "შესრულებულია", en: "Completed" },
  "common.locked": { ka: "დაბლოკილია", en: "Locked" },
  "common.back": { ka: "უკან", en: "Back" },

  "diff.easy": { ka: "ადვილი", en: "Easy" },
  "diff.medium": { ka: "საშუალო", en: "Medium" },
  "diff.hard": { ka: "რთული", en: "Hard" },

  "map.today": { ka: "დღევანდელი დავალებები", en: "Today's quests" },
  "map.expires": { ka: "იწურება შუაღამეს", en: "Expires at midnight" },
  "map.yourSpot": { ka: "შენ აქ ხარ", en: "You are here" },
  "map.allDone": { ka: "ყველა დღევანდელი დავალება შესრულებულია!", en: "All of today's quests are done!" },
  "map.comeBack": { ka: "ხვალ ახალი სამი დაგხვდება", en: "Three new ones tomorrow" },
  "map.changeDistrict": { ka: "რაიონის შეცვლა", en: "Change district" },
  "map.recenter": { ka: "ჩემთან დაბრუნება", en: "Center on me" },
  "map.showAll": { ka: "ყველა დავალების ჩვენება", en: "Show all quests" },
  "map.locating": { ka: "ვეძებ შენს მდებარეობას…", en: "Finding your location…" },

  "quest.open": { ka: "დავალების ნახვა", en: "Open quest" },
  "quest.away": { ka: "მანძილი", en: "away" },
  "quest.reward": { ka: "ჯილდო", en: "Reward" },
  "quest.startProof": { ka: "ფოტოს გადაღება", en: "Take photo" },
  "quest.retake": { ka: "ხელახლა", en: "Retake" },
  "quest.hint": { ka: "მინიშნება", en: "Hint" },
  "quest.completed": { ka: "შესრულებული", en: "Completed" },

  "verify.title": { ka: "დადასტურება მიმდინარეობს", en: "Verifying" },
  "verify.location": { ka: "მდებარეობის შემოწმება", en: "Checking location" },
  "verify.time": { ka: "დროის ფანჯარა", en: "Time window" },
  "verify.photo": { ka: "ფოტოს ავთენტურობა", en: "Photo authenticity" },
  "verify.success": { ka: "დადასტურდა!", en: "Verified!" },
  "verify.earned": { ka: "მიიღე", en: "You earned" },
  "verify.streakUp": { ka: "სტრიკი გაიზარდა", en: "Streak extended" },
  "verify.newBadge": { ka: "ახალი ბეიჯი!", en: "New badge!" },
  "verify.continue": { ka: "გაგრძელება", en: "Continue" },
  "verify.errorTitle": { ka: "შეცდომა", en: "Something went wrong" },
  "verify.errorBody": {
    ka: "ვერ შევამოწმეთ ფოტო. სცადე თავიდან.",
    en: "We couldn't check your photo. Please try again.",
  },
  "verify.rejected": { ka: "ფოტო უარყოფილია", en: "Photo rejected" },
  "verify.review": { ka: "საჭიროებს გადამოწმებას", en: "Needs review" },
  "verify.proofPhoto": { ka: "დამადასტურებელი ფოტო", en: "Proof photo" },
  "verify.selfie": { ka: "სელფი (არასავალდებულო)", en: "Selfie (optional)" },
  "verify.aiChecking": { ka: "AI ამოწმებს ფოტოს…", en: "AI is checking your photo…" },
  "verify.retry": { ka: "თავიდან ცდა", en: "Try again" },
  "verify.submit": { ka: "დადასტურება", en: "Submit for verification" },
  "verify.cameraOnly": {
    ka: "მხოლოდ კამერიდან — გალერეიდან ატვირთვა დაბლოკილია",
    en: "Camera only — gallery uploads are blocked",
  },

  "lb.title": { ka: "ლიდერბორდი", en: "Leaderboard" },
  "lb.district": { ka: "ჩემი რაიონი", en: "My district" },
  "lb.city": { ka: "თბილისი", en: "Tbilisi" },
  "lb.week": { ka: "კვირის", en: "This week" },
  "lb.you": { ka: "შენ", en: "You" },
  "lb.seasonEnds": { ka: "სეზონი სრულდება", en: "Season ends in" },
  "lb.prizes": { ka: "სეზონის პრიზები", en: "Season prizes" },
  "lb.rank": { ka: "ადგილი", en: "Rank" },

  "profile.title": { ka: "პროფილი", en: "Profile" },
  "profile.stats": { ka: "სტატისტიკა", en: "Stats" },
  "profile.totalPoints": { ka: "ჯამური ქულა", en: "Total points" },
  "profile.questsDone": { ka: "შესრულებული", en: "Quests done" },
  "profile.distance": { ka: "გავლილი კმ", en: "Km walked" },
  "profile.badges": { ka: "ბეიჯები", en: "Badges" },
  "profile.calendar": { ka: "სტრიკის კალენდარი", en: "Streak calendar" },
  "profile.language": { ka: "ენა", en: "Language" },
  "profile.reset": { ka: "დემოს განულება", en: "Reset demo" },
  "profile.resetDone": { ka: "დემო განულდა", en: "Demo reset" },

  "exp.title": { ka: "ტურისტის რეჟიმი", en: "Explorer mode" },
  "exp.subtitle": {
    ka: "აირჩიე მარშრუტი ან გახსენი დავალებების სრული კატალოგი",
    en: "Pick a route or unlock the full quest catalogue",
  },
  "exp.routes": { ka: "მარშრუტები", en: "Routes" },
  "exp.catalogue": { ka: "სრული კატალოგი", en: "Full catalogue" },
  "exp.unlock": { ka: "გახსნა", en: "Unlock" },
  "exp.unlocked": { ka: "გახსნილია", en: "Unlocked" },
  "exp.catalogueLocked": {
    ka: "კატალოგი დაბლოკილია",
    en: "Catalogue locked",
  },
  "exp.catalogueBlurb": {
    ka: "გახსენი ყველა დავალება ქალაქში და თვითონ დაგეგმე შენი დღეები.",
    en: "Unlock every quest in the city and plan your own days.",
  },
  "exp.demoPay": { ka: "დემო გადახდა", en: "Demo checkout" },
  "exp.demoPayNote": {
    ka: "ეს დემოა — რეალური გადახდა არ ხდება.",
    en: "This is a demo — no real payment is taken.",
  },
  "exp.pay": { ka: "გადახდა", en: "Pay" },
  "exp.paid": { ka: "წვდომა გააქტიურდა", en: "Access activated" },
  "exp.stops": { ka: "გაჩერება", en: "stops" },

  "welcome.skip": { ka: "გამოტოვება", en: "Skip" },
  "welcome.next": { ka: "შემდეგი", en: "Next" },
  "welcome.start": { ka: "დაწყება", en: "Start playing" },
  "welcome.s1t": { ka: "ქალაქი შენი რუკაა", en: "The city is your map" },
  "welcome.s1d": {
    ka: "ყოველ დღე შენს რაიონში სამი ახალი დავალება ჩნდება — ადვილი, საშუალო და რთული.",
    en: "Every day three fresh quests appear near you — easy, medium and hard.",
  },
  "welcome.s2t": { ka: "დაამტკიცე ფოტოთი", en: "Prove it with a photo" },
  "welcome.s2d": {
    ka: "ადგილზე მისვლის შემდეგ გადაიღე ფოტო. მდებარეობა, დრო და ავთენტურობა ავტომატურად მოწმდება.",
    en: "Snap a photo on the spot. Location, time and authenticity are checked automatically.",
  },
  "welcome.s3t": { ka: "აიღე რაიონი", en: "Own your district" },
  "welcome.s3d": {
    ka: "ქულები, სტრიკი და რაიონული ლიდერბორდი. სეზონის ბოლოს ტოპ 3 პრიზს იღებს.",
    en: "Points, streaks and a district leaderboard. Top 3 win prizes at season's end.",
  },
  "welcome.pick": { ka: "სად ცხოვრობ?", en: "Where do you live?" },
} as const;

export type TKey = keyof typeof dict;

type I18nValue = {
  lang: Lang;
  setLang: (l: Lang) => void;
  t: (key: TKey) => string;
  loc: (value: Localized) => string;
};

const I18nContext = createContext<I18nValue | null>(null);

export function I18nProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<Lang>("ka");

  useEffect(() => {
    const stored = window.localStorage.getItem("cq.lang");
    if (stored === "ka" || stored === "en") setLangState(stored);
  }, []);

  const setLang = useCallback((l: Lang) => {
    setLangState(l);
    window.localStorage.setItem("cq.lang", l);
  }, []);

  const t = useCallback((key: TKey) => dict[key][lang], [lang]);
  const loc = useCallback((value: Localized) => value[lang], [lang]);

  return (
    <I18nContext.Provider value={{ lang, setLang, t, loc }}>{children}</I18nContext.Provider>
  );
}

export function useI18n() {
  const ctx = useContext(I18nContext);
  if (!ctx) throw new Error("useI18n must be used inside I18nProvider");
  return ctx;
}
