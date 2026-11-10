import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from "react";

export type Lang = "ka" | "en";

export type Localized = { ka: string; en: string };

const dict = {
  "app.name": { ka: "Lantern", en: "Lantern" },
  "app.tagline": {
    ka: "ყოველდღიური დავალებები საქართველოს ქალაქებში",
    en: "Daily quests across Georgia",
  },

  "nav.map": { ka: "დღეს", en: "Today" },
  "nav.leaderboard": { ka: "ლიდერბორდი", en: "Ranking" },
  "nav.explorer": { ka: "ტურები", en: "Tours" },
  "nav.profile": { ka: "პროფილი", en: "Profile" },

  "common.points": { ka: "ქულა", en: "pts" },
  "common.point": { ka: "ქულა", en: "pt" },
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
  "map.allDone": {
    ka: "ყველა დღევანდელი დავალება შესრულებულია!",
    en: "All of today's quests are done!",
  },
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
  "verify.success": { ka: "დავალება შესრულებულია!", en: "Quest complete!" },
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
  "verify.proofPhoto": { ka: "გადაიღე დამადასტურებელი ფოტო", en: "Take proof photo" },
  "verify.selfie": { ka: "დაამატე სელფი", en: "Add a selfie" },
  "verify.aiChecking": { ka: "ფოტოს ვამოწმებთ…", en: "Checking your photo…" },
  "verify.retry": { ka: "თავიდან ცდა", en: "Try again" },
  "verify.submit": { ka: "გაგზავნა", en: "Submit" },
  "verify.cameraOnly": {
    ka: "მხოლოდ კამერიდან. გალერეიდან ატვირთვა დაბლოკილია, რომ ყველა დავალება რეალური იყოს.",
    en: "Camera only. Photos from your gallery are blocked so every quest is real.",
  },

  "lb.title": { ka: "ლიდერბორდი", en: "Ranking" },
  "lb.district": { ka: "ჩემი ქალაქი", en: "My city" },
  "lb.city": { ka: "ყველა ქალაქი", en: "All cities" },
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
  "profile.reset": { ka: "პროგრესის განულება", en: "Reset progress" },
  "profile.resetDone": { ka: "დემო განულდა", en: "Demo reset" },

  "exp.title": { ka: "ტურები", en: "Tours" },
  "exp.subtitle": {
    ka: "რამდენიმე დღით ხარ ჩამოსული? ყოველი ტური დავალებების ნაკრებია, რომელიც დღითიდღე გაგატარებს ქალაქში.",
    en: "Visiting for a few days? Each tour is a set of quests that walks you through the city, day by day.",
  },
  "exp.routes": { ka: "ტურები", en: "Tours" },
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
  "welcome.start": { ka: "თამაშის დაწყება", en: "Start playing" },
  "welcome.s1t": { ka: "აირჩიე დავალება", en: "Pick a quest" },
  "welcome.s1d": {
    ka: "ადვილი, საშუალო ან რთული. რაც უფრო შორსაა, მით მეტ ქულას იძლევა.",
    en: "Easy, medium or hard. Harder quests are farther away and worth more.",
  },
  "welcome.s2t": { ka: "იმოგზაურე და გადაიღე ფოტო", en: "Go there and take a photo" },
  "welcome.s2d": {
    ka: "გადაიღე კამერით ადგილზე. გალერეიდან ატვირთვა დაუშვებელია.",
    en: "Use your camera on the spot. Gallery uploads aren't allowed.",
  },
  "welcome.s3t": { ka: "მოაგროვე ქულები, შეინარჩუნე სტრიკი", en: "Earn points, keep your streak" },
  "welcome.s3d": {
    ka: "აიწიე ლიდერბორდზე. სეზონის ბოლოს ტოპ 3 პრიზს იღებს.",
    en: "Climb the ranking. The top 3 win prizes at the end of each season.",
  },
  "welcome.pick": { ka: "რომელ ქალაქში თამაშობ?", en: "Which city do you play in?" },

  "today.newIn": { ka: "ახალი დავალებები", en: "New quests in" },
  "today.progress": { ka: "{done}/{total} შესრულებულია", en: "{done} of {total} done" },
  "today.legend": {
    ka: "რიცხვი ნიშნავს, რამდენ ქულას იძლევა დავალება.",
    en: "The number is the points a quest is worth.",
  },
  "today.toggle": { ka: "დავალებების ჩვენება ან დამალვა", en: "Show or hide today's quests" },
  "today.allDone": {
    ka: "დღევანდელი ყველა დავალება შესრულებულია. ხვალ ახლები დაგხვდება.",
    en: "All of today's quests are done. New ones arrive tomorrow.",
  },

  "quest.showOnMap": { ka: "რუკაზე ჩვენება", en: "Show on map" },
  "quest.proofTitle": { ka: "დაამტკიცე, რომ იქ იყავი", en: "Prove you were there" },
  "quest.required": { ka: "სავალდებულო", en: "Required" },
  "quest.optional": { ka: "არასავალდებულო", en: "Optional" },
  "quest.submitFor": { ka: "გაგზავნა {n} ქულაზე", en: "Submit for {n} pts" },
  "quest.accepted": { ka: "შენი ფოტო მიღებულია:", en: "Your photo was accepted for" },
  "quest.left": { ka: "დღეს კიდევ {n}", en: "{n} to go today" },
  "verify.nextQuest": { ka: "შემდეგი დავალება", en: "Next quest" },
  "verify.seeRanking": { ka: "ლიდერბორდის ნახვა", en: "See the ranking" },

  "welcome.headline": {
    ka: "გაიცანი შენი ქალაქი, დავალება დავალებით",
    en: "Explore your city, one quest at a time",
  },
  "welcome.sub": {
    ka: "ყოველ დღე სამი ახალი დავალება გიჩნდება შენს გარშემო. მიდი ადგილზე, გადაიღე ფოტო და აიღე ქულები.",
    en: "Three new quests appear near you every day. Visit the place, take a photo, earn points.",
  },
  "welcome.haveAccount": { ka: "უკვე გაქვს ანგარიში?", en: "Already have an account?" },
  "welcome.signIn": { ka: "შესვლა", en: "Sign in" },

  "lb.allTime": { ka: "ქულები მთელი დროის განმავლობაში", en: "All-time points" },
  "lb.prizeLine": { ka: "ტოპ 3 იღებს სეზონის პრიზებს", en: "Top 3 win season prizes" },
  "lb.position": { ka: "შენი ადგილი", en: "Your position" },
  "lb.joinHint": {
    ka: "შეასრულე დავალება და შეხვალ ლიდერბორდში",
    en: "Complete a quest to join the ranking",
  },

  "profile.guest": { ka: "სტუმარი მოთამაშე", en: "Guest player" },
  "profile.guestNote": {
    ka: "პროგრესი ინახება მხოლოდ ამ მოწყობილობაზე",
    en: "Progress is saved on this device only",
  },
  "profile.signIn": { ka: "შესვლა", en: "Sign in" },
  "profile.signOut": { ka: "გასვლა", en: "Sign out" },
  "profile.dayStreak": { ka: "დღიანი სტრიკი", en: "Day streak" },
  "profile.next": { ka: "შემდეგი", en: "Next" },
  "profile.allBadges": { ka: "ყველა ბეიჯი გახსნილია!", en: "All badges unlocked!" },
  "profile.settings": { ka: "პარამეტრები", en: "Settings" },
  "profile.myDistrict": { ka: "ქალაქი", en: "City" },
  "profile.savedOnline": {
    ka: "პროგრესი ინახება შენს ანგარიშზე",
    en: "Progress is saved to your account",
  },

  "auth.title": { ka: "შესვლა", en: "Sign in" },
  "auth.create": { ka: "ანგარიშის შექმნა", en: "Create account" },
  "auth.blurb": {
    ka: "შეინახე ქულები, სტრიკი და ბეიჯები და ითამაშე ნებისმიერ მოწყობილობაზე.",
    en: "Save your points, streak and badges so you never lose them, and play on any device.",
  },
  "auth.google": { ka: "გაგრძელება Google-ით", en: "Continue with Google" },
  "auth.or": { ka: "ან ელფოსტით", en: "or use email" },
  "auth.email": { ka: "ელფოსტა", en: "Email" },
  "auth.password": { ka: "პაროლი", en: "Password" },
  "auth.passwordHint": { ka: "მინიმუმ 6 სიმბოლო", en: "At least 6 characters" },
  "auth.signUp": { ka: "რეგისტრაცია", en: "Sign up" },
  "auth.noAccount": { ka: "ახალი ხარ?", en: "New here?" },
  "auth.haveAccount": { ka: "უკვე გაქვს ანგარიში?", en: "Have an account?" },
  "auth.signingIn": { ka: "შენ შეგყავს ანგარიშში…", en: "Signing you in…" },
  "auth.guest": { ka: "გაგრძელება ანგარიშის გარეშე", en: "Continue without an account" },
  "auth.googleFailed": {
    ka: "Google-ით შესვლა ვერ დასრულდა. სცადე თავიდან.",
    en: "Google sign-in didn't finish. Please try again.",
  },

  "lb.loading": { ka: "რეიტინგი იტვირთება…", en: "Loading the ranking…" },
  "lb.loadError": { ka: "რეიტინგი ვერ ჩაიტვირთა.", en: "Couldn't load the ranking." },
  "lb.retry": { ka: "თავიდან ცდა", en: "Try again" },
  "lb.empty": {
    ka: "ჯერ არავინაა რეიტინგში. შეასრულე დავალება და პირველი იყავი!",
    en: "No one is on the ranking yet. Complete a quest and be the first!",
  },
  "lb.emptyCity": { ka: "შენს ქალაქში ჯერ მოთამაშე არ არის.", en: "No players in your city yet." },
  "lb.joinTitle": { ka: "შემოგვიერთდი რეიტინგში", en: "Join the ranking" },
  "lb.joinHintGuest": {
    ka: "შედი ანგარიშში და აირჩიე ზედმეტსახელი",
    en: "Sign in and choose a nickname",
  },
  "lb.chooseNick": { ka: "აირჩიე ზედმეტსახელი", en: "Choose a nickname" },
  "lb.chooseNickHint": {
    ka: "ეს სახელი გამოჩნდება რეიტინგში",
    en: "This name appears on the ranking",
  },
  "lb.choose": { ka: "არჩევა", en: "Choose" },

  "nick.title": { ka: "შენი ზედმეტსახელი", en: "Your nickname" },
  "nick.label": { ka: "ზედმეტსახელი", en: "Nickname" },
  "nick.hint": {
    ka: "3-დან 20 სიმბოლომდე: ასოები, ციფრები ან ქვედა ტირე. ყველას დაენახვება.",
    en: "3 to 20 letters, numbers or underscores. Everyone can see it.",
  },
  "nick.save": { ka: "შენახვა", en: "Save" },
  "nick.taken": {
    ka: "ეს ზედმეტსახელი დაკავებულია. სცადე სხვა.",
    en: "That nickname is taken. Try another.",
  },
  "nick.invalid": {
    ka: "გამოიყენე 3-დან 20 სიმბოლომდე: ასოები, ციფრები, ინტერვალი ან ქვედა ტირე.",
    en: "Use 3 to 20 letters, numbers, spaces or underscores.",
  },
  "nick.error": {
    ka: "ზედმეტსახელი ვერ შეინახა. სცადე თავიდან.",
    en: "Couldn't save your nickname. Please try again.",
  },
  "profile.nickname": { ka: "ზედმეტსახელი", en: "Nickname" },
  "profile.nickNotSet": { ka: "არ არის არჩეული", en: "Not set" },
} as const;

export type TKey = keyof typeof dict;

type I18nValue = {
  lang: Lang;
  setLang: (l: Lang) => void;
  t: (key: TKey) => string;
  loc: (value: Localized) => string;
  /** "1 pt", "2 pts" */
  pts: (n: number) => string;
};

const I18nContext = createContext<I18nValue | null>(null);

export function I18nProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<Lang>("en");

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
  const pts = useCallback(
    (n: number) => `${n} ${dict[n === 1 ? "common.point" : "common.points"][lang]}`,
    [lang],
  );

  return (
    <I18nContext.Provider value={{ lang, setLang, t, loc, pts }}>{children}</I18nContext.Provider>
  );
}

export function useI18n() {
  const ctx = useContext(I18nContext);
  if (!ctx) throw new Error("useI18n must be used inside I18nProvider");
  return ctx;
}
