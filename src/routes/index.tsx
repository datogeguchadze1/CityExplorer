import { createFileRoute, useNavigate } from "@tanstack/react-router";
import { lazy, useEffect, useMemo, useState } from "react";
import { Check, ChevronRight, ChevronUp, Clock } from "lucide-react";
import { BottomNav, TopBar } from "@/components/AppShell";
import { ClientOnly } from "@/components/ClientOnly";
import { QuestSheet } from "@/components/QuestSheet";
import { nearbyQuests, type Difficulty, type Quest } from "@/data/quests";
import { useI18n } from "@/i18n";
import { useAuth } from "@/state/auth";
import { useProgress } from "@/state/progress";
import { getCity } from "@/data/cities";
import { cn } from "@/lib/utils";

const QuestMap = lazy(() => import("@/components/QuestMap"));

const diffBadge: Record<Difficulty, string> = {
  easy: "bg-easy text-easy-foreground",
  medium: "bg-medium text-medium-foreground",
  hard: "bg-hard text-hard-foreground",
};
const diffText: Record<Difficulty, string> = {
  easy: "text-easy",
  medium: "text-medium",
  hard: "text-hard",
};

export const Route = createFileRoute("/")({
  head: () => ({
    meta: [
      { title: "Quest Tbilisi: a daily city game" },
      {
        name: "description",
        content:
          "Three new quests near you every day. Take a photo, earn points, climb the ranking.",
      },
      { property: "og:title", content: "Quest Tbilisi: a daily city game" },
      {
        property: "og:description",
        content: "Three quests a day around you. Prove it with a photo and earn points.",
      },
    ],
  }),
  component: TodayPage,
});

function TodayPage() {
  const { t, loc } = useI18n();
  const navigate = useNavigate();
  const { user, loading } = useAuth();
  const { completed, onboarded, ready, cityId } = useProgress();
  const [selected, setSelected] = useState<Quest | null>(null);
  // The quest we are routing to; stays set after the sheet closes so the route stays visible.
  const [activeId, setActiveId] = useState<string | null>(null);
  // Quests follow the phone's GPS; without it we use the middle of the chosen city.
  const [gps, setGps] = useState<[number, number] | null>(null);
  const center = gps ?? getCity(cityId).center;
  const [locating, setLocating] = useState(true);
  const [hasLocation, setHasLocation] = useState(false);
  const [open, setOpen] = useState(true);
  const [left, setLeft] = useState<{ h: number; m: number } | null>(null);

  // First visit goes through the welcome screen.
  useEffect(() => {
    if (ready && !loading && !user && !onboarded) void navigate({ to: "/welcome" });
  }, [ready, loading, user, onboarded, navigate]);

  useEffect(() => {
    if (window.innerHeight < 700) setOpen(false);
  }, []);

  useEffect(() => {
    const tick = () => {
      const now = new Date();
      const midnight = new Date(now);
      midnight.setHours(24, 0, 0, 0);
      const mins = Math.max(0, Math.round((midnight.getTime() - now.getTime()) / 60000));
      setLeft({ h: Math.floor(mins / 60), m: mins % 60 });
    };
    tick();
    const id = setInterval(tick, 30000);
    return () => clearInterval(id);
  }, []);

  useEffect(() => {
    if (!("geolocation" in navigator)) {
      setLocating(false);
      return;
    }
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        setGps([pos.coords.longitude, pos.coords.latitude]);
        setHasLocation(true);
        setLocating(false);
      },
      () => setLocating(false),
      { enableHighAccuracy: true, timeout: 8000, maximumAge: 60000 },
    );
  }, []);

  const quests = useMemo(() => nearbyQuests(center), [center]);
  const doneCount = quests.filter((q) => completed.includes(q.id)).length;
  const allDone = doneCount === quests.length;

  const openQuest = (q: Quest) => {
    setSelected(q);
    setActiveId(q.id);
  };

  return (
    <div className="flex h-[100dvh] flex-col bg-background">
      <TopBar title={t("nav.map")} />

      <main className="flex min-h-0 flex-1 flex-col">
        <div className="relative min-h-0 flex-1">
          <ClientOnly
            fallback={
              <div className="grid h-full place-items-center text-sm text-muted-foreground">…</div>
            }
          >
            <QuestMap
              center={center}
              quests={quests}
              completed={completed}
              selectedId={activeId}
              onSelect={openQuest}
            />
          </ClientOnly>
        </div>

        <section
          aria-label={t("map.today")}
          className="shrink-0 rounded-t-3xl border-t border-border bg-background px-4 pb-3 pt-2 shadow-[0_-12px_28px_rgba(0,0,0,0.35)]"
        >
          <button
            type="button"
            onClick={() => setOpen((o) => !o)}
            aria-expanded={open}
            aria-label={t("today.toggle")}
            className="flex w-full items-center justify-between gap-3 py-2 text-left"
          >
            <span>
              <span className="block font-display text-xl font-semibold">{t("map.today")}</span>
              <span className="mt-0.5 flex items-center gap-1.5 text-[13px] text-muted-foreground">
                <Clock className="size-3.5" aria-hidden />
                {locating
                  ? t("map.locating")
                  : left
                    ? `${t("today.newIn")} ${left.h} h ${left.m} min`
                    : ""}
              </span>
            </span>
            <span className="flex items-center gap-2 text-sm font-semibold text-muted-foreground">
              {t("today.progress")
                .replace("{done}", String(doneCount))
                .replace("{total}", String(quests.length))}
              <ChevronUp
                className={cn("size-5 transition-transform", open && "rotate-180")}
                aria-hidden
              />
            </span>
          </button>

          {open && (
            <>
              {allDone && (
                <p className="mt-2 rounded-xl bg-easy/15 px-3 py-2 text-sm font-medium text-easy">
                  {t("today.allDone")}
                </p>
              )}
              <ul className="mt-2 space-y-2">
                {quests.map((q) => {
                  const done = completed.includes(q.id);
                  return (
                    <li key={q.id}>
                      <button
                        type="button"
                        onClick={() => openQuest(q)}
                        className="flex min-h-16 w-full items-center gap-3 rounded-2xl border border-border bg-card px-3 py-2.5 text-left transition-colors hover:bg-secondary"
                      >
                        <span
                          className={cn(
                            "grid size-10 shrink-0 place-items-center rounded-full font-display text-[17px] font-bold",
                            diffBadge[q.difficulty],
                            done && "opacity-60",
                          )}
                        >
                          {done ? <Check className="size-5" aria-hidden /> : q.points}
                        </span>
                        <span className="min-w-0 flex-1">
                          <span
                            className={cn(
                              "block truncate text-[15px] font-semibold",
                              done && "text-muted-foreground line-through",
                            )}
                          >
                            {loc(q.title)}
                          </span>
                          <span className="mt-0.5 block text-[13px] text-muted-foreground">
                            <span className={cn("font-semibold", diffText[q.difficulty])}>
                              {t(`diff.${q.difficulty}` as "diff.easy")}
                            </span>{" "}
                            · {q.distanceKm} km {t("quest.away")}
                          </span>
                        </span>
                        <ChevronRight
                          className="size-5 shrink-0 text-muted-foreground"
                          aria-hidden
                        />
                      </button>
                    </li>
                  );
                })}
              </ul>
              <p className="mt-2 text-center text-xs text-muted-foreground">{t("today.legend")}</p>
            </>
          )}
        </section>
      </main>
      <BottomNav />

      <QuestSheet
        quest={selected}
        hasLocation={hasLocation}
        remaining={quests.length - doneCount}
        onOpenChange={(o) => !o && setSelected(null)}
      />
    </div>
  );
}
