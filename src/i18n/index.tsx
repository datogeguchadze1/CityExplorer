import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from "react";

export type Lang = "ka" | "en";

export type Localized = { ka: string; en: string };

const dict = {
  "app.name": { ka: "Lantern", en: "Lantern" },

  "nav.map": { ka: "დღეს", en: "Today" },
  "nav.leaderboard": { ka: "ლიდერბორდი", en: "Ranking" },
  "nav.explorer": { ka: "ტურები", en: "Tours" },
  "nav.profile": { ka: "პროფილი", en: "Profile" },

  "common.points": { ka: "ქულა", en: "pts" },
  "common.point": { ka: "ქულა", en: "pt" },
  "common.day": { ka: "დღე", en: "day" },
  "common.days": { ka: "დღე", en: "days" },
  "common.streak": { ka: "სტრიკი", en: "Streak" },
  "common.locked": { ka: "დაბლოკილია", en: "Locked" },
  "common.back": { ka: "უკან", en: "Back" },

  "diff.easy": { ka: "ადვილი", en: "Easy" },
  "diff.medium": { ka: "საშუალო", en: "Medium" },
  "diff.hard": { ka: "რთული", en: "Hard" },

  "map.today": { ka: "დღევანდელი დავალებები", en: "Today's quests" },
  "map.recenter": { ka: "ჩემთან დაბრუნება", en: "Center on me" },
  "map.showAll": { ka: "ყველა დავალების ჩვენება", en: "Show all quests" },
  "map.locating": { ka: "ვეძებ შენს მდებარეობას…", en: "Finding your location…" },

  "quest.away": { ka: "მანძილი", en: "away" },
  "quest.hint": { ka: "მინიშნება", en: "Hint" },
  "quest.completed": { ka: "შესრულებული", en: "Completed" },

  "verify.success": { ka: "დავალება შესრულებულია!", en: "Quest complete!" },
  "verify.earned": { ka: "მიიღე", en: "You earned" },
  "verify.newBadge": { ka: "ახალი ბეიჯი!", en: "New badge!" },
  "verify.errorTitle": { ka: "შეცდომა", en: "Something went wrong" },
  "verify.noLocation": {
    ka: "ვერ დავადგინეთ შენი მდებარეობა. ჩართე ლოკაცია და სცადე თავიდან.",
    en: "We couldn't get your location. Turn on location for this site and try again.",
  },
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
  "verify.cameraOnly": {
    ka: "მხოლოდ კამერიდან. გალერეიდან ატვირთვა დაბლოკილია, რომ ყველა დავალება რეალური იყოს.",
    en: "Camera only. Photos from your gallery are blocked so every quest is real.",
  },

  "lb.title": { ka: "ლიდერბორდი", en: "Ranking" },
  "lb.district": { ka: "ჩემი ქალაქი", en: "My city" },
  "lb.city": { ka: "ყველა ქალაქი", en: "All cities" },
  "lb.week": { ka: "ამ კვირის", en: "This week" },
  "lb.season": { ka: "სეზონი", en: "Season" },
  "lb.allTimeTab": { ka: "მთელი დროის", en: "All time" },
  "lb.weekHeading": { ka: "ქულები ამ კვირაში", en: "Points this week" },
  "lb.daysLeft": { ka: "დარჩა {n} დღე", en: "{n} days left" },
  "lb.emptyPeriod": {
    ka: "ამ პერიოდში ჯერ არავის აქვს ქულა. იყავი პირველი!",
    en: "Nobody has points in this period yet. Be the first!",
  },
  "lb.you": { ka: "შენ", en: "You" },

  "profile.title": { ka: "პროფილი", en: "Profile" },
  "profile.totalPoints": { ka: "ჯამური ქულა", en: "Total points" },
  "profile.questsDone": { ka: "შესრულებული", en: "Quests done" },
  "profile.distance": { ka: "გავლილი კმ", en: "Km walked" },
  "profile.badges": { ka: "ბეიჯები", en: "Badges" },
  "profile.language": { ka: "ენა", en: "Language" },

  "exp.title": { ka: "ტურები", en: "Tours" },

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
  "auth.checkEmail": { ka: "შეამოწმე ელფოსტა", en: "Check your email" },
  "auth.checkEmailBody": {
    ka: "დადასტურების ბმული გავაგზავნეთ მისამართზე {email}. გახსენი და გააგრძელე.",
    en: "We sent a confirmation link to {email}. Open it to finish creating your account.",
  },
  "auth.resend": { ka: "ბმულის თავიდან გაგზავნა", en: "Send the link again" },
  "auth.resent": { ka: "გაგზავნილია. შეამოწმე ელფოსტა.", en: "Sent. Check your inbox." },
  "auth.backToSignIn": { ka: "შესვლის გვერდზე დაბრუნება", en: "Back to sign in" },
  "auth.forgot": { ka: "დაგავიწყდა პაროლი?", en: "Forgot your password?" },
  "auth.forgotTitle": { ka: "პაროლის აღდგენა", en: "Reset your password" },
  "auth.forgotBody": {
    ka: "მიუთითე ელფოსტა და გამოგიგზავნით ბმულს ახალი პაროლის დასაყენებლად.",
    en: "Enter your email and we'll send you a link to choose a new password.",
  },
  "auth.sendLink": { ka: "ბმულის გაგზავნა", en: "Send reset link" },
  "auth.forgotSent": {
    ka: "თუ ამ მისამართით ანგარიში არსებობს, ბმული გაგზავნილია.",
    en: "If an account exists for that address, a reset link is on its way.",
  },
  "auth.newPassword": { ka: "ახალი პაროლი", en: "New password" },
  "auth.savePassword": { ka: "პაროლის შენახვა", en: "Save password" },
  "auth.resetDone": {
    ka: "პაროლი შეცვლილია. ახლა შეგიძლია შესვლა.",
    en: "Password changed. You can sign in now.",
  },
  "auth.confirming": { ka: "ელფოსტას ვადასტურებთ…", en: "Confirming your email…" },
  "auth.linkBad": {
    ka: "ბმული არასწორია ან ვადაგასულია.",
    en: "This link is invalid or has expired.",
  },
  "auth.signingIn": { ka: "შენ შეგყავს ანგარიშში…", en: "Signing you in…" },
  "auth.guest": { ka: "გაგრძელება ანგარიშის გარეშე", en: "Continue without an account" },
  "auth.invite": { ka: "მოსაწვევი კოდი", en: "Invite code" },
  "auth.inviteHint": {
    ka: "Lantern ჯერ მხოლოდ მოწვეულებისთვისაა. კოდი მოგცა იმან, ვინც გიწვევს.",
    en: "Lantern is invite-only for now. Use the code the person who invited you gave you.",
  },
  "auth.inviteFirst": {
    ka: "ჯერ შეიყვანე მოსაწვევი კოდი.",
    en: "Enter your invite code first.",
  },
  "auth.inviteNeeded": {
    ka: "Lantern ჯერ მხოლოდ მოწვეულებისთვისაა. აირჩიე „ანგარიშის შექმნა“ და შეიყვანე კოდი.",
    en: "Lantern is invite-only for now. Choose Create account and enter your invite code first.",
  },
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
  "app.get": { ka: "აპლიკაციის დაყენება", en: "Get the app" },
  "app.getBody": {
    ka: "დააყენე Lantern ტელეფონზე: ხატულა მთავარ ეკრანზე, სრულ ეკრანზე გაიხსნება და უფრო სწრაფად ჩაირთვება.",
    en: "Put Lantern on your phone: an icon on the home screen, full screen, and it opens faster.",
  },
  "app.install": { ka: "დაყენება", en: "Install the app" },
  "app.iosSteps": {
    ka: "iPhone-ზე: გახსენი ეს გვერდი Safari-ში, დააჭირე გაზიარების ღილაკს (კვადრატი ისრით) და აირჩიე „მთავარ ეკრანზე დამატება“.",
    en: "On iPhone: open this page in Safari, tap the Share button (the square with an arrow), then choose “Add to Home Screen”.",
  },
  "app.otherSteps": {
    ka: "ბრაუზერის მენიუში აირჩიე „აპლიკაციის დაყენება“ ან „მთავარ ეკრანზე დამატება“.",
    en: "In your browser's menu choose “Install app” or “Add to Home screen”.",
  },
  "exp.intro": {
    ka: "უფასო საფეხმავლო მარშრუტები თბილისში, რეალური ადგილებით.",
    en: "Free walking tours through Tbilisi, made of real places.",
  },
  "exp.loading": { ka: "ტურები იტვირთება…", en: "Loading the tours…" },
  "exp.loadError": { ka: "ტურები ვერ ჩაიტვირთა.", en: "Couldn't load the tours." },
  "exp.notFound": { ka: "ეს ტური ვერ მოიძებნა.", en: "We couldn't find that tour." },
  "exp.allTours": { ka: "ყველა ტური", en: "All tours" },
  "exp.places": { ka: "ადგილი", en: "places" },
  "exp.hour": { ka: "სთ", en: "h" },
  "exp.min": { ka: "წთ", en: "min" },
  "exp.visited": { ka: "მონახულებულია", en: "visited" },
  "exp.openMaps": { ka: "რუკაზე ნახვა", en: "Open in Maps" },
  "exp.howItWorks": {
    ka: "ტური გზამკვლევია. ადგილი ქულებს მაშინ გაძლევს, როცა დღევანდელ დავალებებში გამოჩნდება და იქ ფოტოს გადაიღებ.",
    en: "A tour is a guide. A place earns points when it shows up in today's quests and you photograph it there.",
  },
  "exp.soonTitle": { ka: "მარშრუტები მალე გამოჩნდება", en: "Guided tours are coming soon" },
  "exp.soonBody": {
    ka: "ვარჩევთ რეალურ ადგილებს, რომ ყოველი მარშრუტი ღირდეს გავლად. ჯერჯერობით ყოველდღიური დავალებები ქალაქის გაცნობის საუკეთესო გზაა.",
    en: "We're hand-picking real places so every tour is worth walking. For now, your daily quests are the best way to explore.",
  },
  "exp.soonCta": { ka: "დღევანდელი დავალებები", en: "See today's quests" },

  "today.signInTitle": {
    ka: "შედი ანგარიშში დღის დავალებების მისაღებად",
    en: "Sign in to get your daily quests",
  },
  "today.signInBody": {
    ka: "შენი სამი დავალება არჩეულია შენს გარშემო არსებული რეალური ადგილებიდან და ინახება შენს ანგარიშზე.",
    en: "Your three quests are chosen from real places around you and saved to your account.",
  },
  "today.signInCta": { ka: "შესვლა ან ანგარიშის შექმნა", en: "Sign in or create an account" },
  "today.loadError": {
    ka: "დღევანდელი დავალებები ვერ ჩაიტვირთა.",
    en: "Couldn't load today's quests.",
  },
  "today.empty": {
    ka: "შენს ახლოს ჯერ დავალებები არ არის. ახალ ადგილებს ვამატებთ: მოგვიანებით შემოიხედე ან პროფილში სხვა ქალაქი აირჩიე.",
    en: "No quests near you yet. We're adding more places, so check back soon or pick another city in Profile.",
  },
  "today.noLocation": {
    ka: "მდებარეობა გამორთულია, ამიტომ დავალებები ქალაქის ცენტრთანაა. ჩართე ახლომდებარე დავალებებისთვის.",
    en: "Location is off, so these quests are around the middle of your city. Turn it on for quests near you.",
  },

  "cat.landmark": { ka: "ღირსშესანიშნაობა", en: "Landmark" },
  "cat.viewpoint": { ka: "ხედი", en: "Viewpoint" },
  "cat.art": { ka: "ხელოვნება", en: "Art" },
  "cat.culture": { ka: "კულტურა", en: "Culture" },
  "cat.history": { ka: "ისტორია", en: "History" },
  "cat.nature": { ka: "ბუნება", en: "Nature" },
  "cat.food": { ka: "საკვები", en: "Food" },
  "cat.architecture": { ka: "არქიტექტურა", en: "Architecture" },
  "cat.other": { ka: "ადგილი", en: "Place" },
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
