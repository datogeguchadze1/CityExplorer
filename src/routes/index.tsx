import { createFileRoute } from "@tanstack/react-router";
import { lazy, useEffect, useMemo, useState } from "react";
import { Clock, Loader2, Navigation } from "lucide-react";
import { BottomNav, TopBar } from "@/components/AppShell";
import { ClientOnly } from "@/components/ClientOnly";
import { QuestSheet } from "@/components/QuestSheet";
import { nearbyQuests, type Quest } from "@/data/quests";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";

const QuestMap = lazy(() => import("@/components/QuestMap"));

const TBILISI: [number, number] = [44.793, 41.71];

export const Route = createFileRoute("/")({
  head: () => ({
    meta: [
      { title: "Quest Tbilisi — ყოველდღიური ქალაქური თამაში" },
      {
        name: "description",
        content: "შენს გარშემო ყოველდღე სამი ახალი დავალება რუკაზე: ქულები, სტრიკი და ლიდერბორდი.",
      },
      { property: "og:title", content: "Quest Tbilisi — ყოველდღიური ქალაქური თამაში" },
      {
        property: "og:description",
        content: "სამი დავალება ყოველ დღე შენს ირგვლივ. დაამტკიცე ფოტოთი, აიღე ქულები.",
      },
    ],
  }),
  component: MapPage,
});

function MapPage() {
  const { t } = useI18n();
  const { completed } = useProgress();
  const [selected, setSelected] = useState<Quest | null>(null);
  // The quest we are routing to; stays set after the sheet closes so the route stays visible.
  const [activeId, setActiveId] = useState<string | null>(null);
  const [center, setCenter] = useState<[number, number]>(TBILISI);
  const [locating, setLocating] = useState(true);
  const [hasLocation, setHasLocation] = useState(false);

  useEffect(() => {
    if (!("geolocation" in navigator)) {
      setLocating(false);
      return;
    }
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        setCenter([pos.coords.longitude, pos.coords.latitude]);
        setHasLocation(true);
        setLocating(false);
      },
      () => setLocating(false),
      { enableHighAccuracy: true, timeout: 8000, maximumAge: 60000 },
    );
  }, []);

  const quests = useMemo(() => nearbyQuests(center), [center]);
  const doneCount = quests.filter((q) => completed.includes(q.id)).length;

  return (
    <div className="flex h-[100dvh] flex-col bg-[image:var(--gradient-night)]">
      <TopBar />
      <main className="relative flex-1 overflow-hidden">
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
            onSelect={(q) => {
              setSelected(q);
              setActiveId(q.id);
            }}
          />
        </ClientOnly>

        <div className="pointer-events-none absolute inset-x-0 top-0 flex justify-center p-3">
          <div className="surface-card pointer-events-auto flex items-center gap-2 rounded-full px-4 py-2 text-xs font-semibold shadow-lg">
            {locating ? (
              <>
                <Loader2 className="size-3.5 animate-spin text-primary" />
                {t("map.locating")}
              </>
            ) : (
              <>
                <Navigation className="size-3.5 text-primary" />
                {t("map.today")} · {doneCount}/{quests.length}
                <span className="flex items-center gap-1 font-normal text-muted-foreground">
                  <Clock className="size-3" />
                  {t("map.expires")}
                </span>
              </>
            )}
          </div>
        </div>
      </main>
      <BottomNav />

      <QuestSheet
        quest={selected}
        hasLocation={hasLocation}
        onOpenChange={(o) => !o && setSelected(null)}
      />
    </div>
  );
}
