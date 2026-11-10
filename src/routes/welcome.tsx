import { createFileRoute, Link, useNavigate } from "@tanstack/react-router";
import { Globe } from "lucide-react";
import { cities } from "@/data/cities";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/welcome")({
  head: () => ({
    meta: [
      { title: "Welcome: Lantern" },
      {
        name: "description",
        content: "How Lantern works: daily quests, photo proof and a city-wide ranking.",
      },
      { property: "og:title", content: "Welcome: Lantern" },
      { property: "og:description", content: "Three steps and the city becomes a game." },
    ],
  }),
  component: WelcomePage,
});

function WelcomePage() {
  const { t, loc, lang, setLang } = useI18n();
  const { setCity, cityId, finishOnboarding } = useProgress();
  const navigate = useNavigate();

  const steps = [
    { title: t("welcome.s1t"), body: t("welcome.s1d") },
    { title: t("welcome.s2t"), body: t("welcome.s2d") },
    { title: t("welcome.s3t"), body: t("welcome.s3d") },
  ];

  const start = () => {
    finishOnboarding();
    void navigate({ to: "/" });
  };

  return (
    <div className="min-h-screen bg-background px-6 pb-6 pt-7">
      <div className="mx-auto flex min-h-[calc(100vh-3.25rem)] w-full max-w-md flex-col">
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <img src="/favicon.svg" alt="" className="size-8 rounded-lg" />
            <span className="font-display text-lg font-semibold">{t("app.name")}</span>
          </div>
          <button
            type="button"
            onClick={() => setLang(lang === "en" ? "ka" : "en")}
            aria-label="Change language"
            className="inline-flex h-11 items-center gap-2 rounded-full border border-border px-3.5 text-sm font-medium transition-colors hover:bg-secondary"
          >
            <Globe className="size-[18px] text-muted-foreground" aria-hidden />
            {lang === "en" ? "EN" : "ქარ"}
          </button>
        </div>

        <h1 className="mt-7 font-display text-[32px] font-bold leading-[1.12] tracking-tight">
          {t("welcome.headline")}
        </h1>
        <p className="mt-2.5 text-[15px] leading-relaxed text-muted-foreground">
          {t("welcome.sub")}
        </p>

        <ol className="mt-5 space-y-2.5">
          {steps.map((s, i) => (
            <li
              key={s.title}
              className="flex items-start gap-3.5 rounded-2xl border border-border bg-card p-3.5"
            >
              <span className="grid size-8 shrink-0 place-items-center rounded-full bg-primary font-display text-[15px] font-bold text-primary-foreground">
                {i + 1}
              </span>
              <div>
                <p className="text-[15px] font-semibold">{s.title}</p>
                <p className="mt-0.5 text-sm leading-snug text-muted-foreground">{s.body}</p>
              </div>
            </li>
          ))}
        </ol>

        {cities.length > 1 && (
          <h2 className="mt-5 text-[15px] font-semibold">{t("welcome.pick")}</h2>
        )}
        <div className={cn("mt-2.5 flex flex-wrap gap-2", cities.length < 2 && "hidden")}>
          {cities.map((d) => {
            const on = cityId === d.id;
            return (
              <button
                key={d.id}
                type="button"
                aria-pressed={on}
                onClick={() => setCity(d.id)}
                className={cn(
                  "h-11 rounded-full border px-[18px] text-sm transition-colors",
                  on
                    ? "border-2 border-primary bg-secondary font-semibold"
                    : "border-border font-medium hover:bg-secondary",
                )}
              >
                {loc(d.name)}
              </button>
            );
          })}
        </div>

        <div className="flex-1" />

        <button
          type="button"
          onClick={start}
          className="mt-6 h-[54px] w-full rounded-2xl bg-primary font-display text-[17px] font-semibold text-primary-foreground transition-colors hover:bg-primary/90"
        >
          {t("welcome.start")}
        </button>
        <Link
          to="/login"
          className="mt-1.5 flex h-11 items-center justify-center text-sm text-muted-foreground"
        >
          {t("welcome.haveAccount")}
          <span className="ml-1.5 font-medium text-primary underline">{t("welcome.signIn")}</span>
        </Link>
      </div>
    </div>
  );
}
