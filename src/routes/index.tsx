import { createFileRoute } from "@tanstack/react-router";
import { lazy, useMemo, useState } from "react";
import { Check, ChevronRight, Clock, MapPin } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { ClientOnly } from "@/components/ClientOnly";
import { QuestSheet } from "@/components/QuestSheet";
import { districts } from "@/data/districts";
import { getQuests, type Quest } from "@/data/quests";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { cn } from "@/lib/utils";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";

const QuestMap = lazy(() => import("@/components/QuestMap"));

export const Route = createFileRoute("/")({
  head: () => ({
    meta: [
      { title: "Quest Tbilisi — ყოველდღიური ქალაქური თამაში" },
      {
        name: "description",
        content:
          "თბილისის რუკაზე ყოველდღე სამი ახალი დავალება: ქულები, სტრიკი და რაიონული ლიდერბორდი.",
      },
      { property: "og:title", content: "Quest Tbilisi — ყოველდღიური ქალაქური თამაში" },
      {
        property: "og:description",
        content: "სამი დავალება ყოველ დღე შენს რაიონში. დაამტკიცე ფოტოთი, აიღე ქულები.",
      },
    ],
  }),
  component: MapPage,
});

const diffClass: Record<string, string> = {
  easy: "bg-easy/15 text-easy border-easy/30",
  medium: "bg-medium/15 text-medium border-medium/30",
  hard: "bg-hard/15 text-hard border-hard/30",
};

function MapPage() {
  const { t, loc } = useI18n();
  const { districtId, setDistrict, completed } = useProgress();
  const [selected, setSelected] = useState<Quest | null>(null);

  const district = useMemo(
    () => districts.find((d) => d.id === districtId) ?? districts[0]!,
    [districtId],
  );
  const quests = useMemo(() => getQuests(district.id), [district.id]);
  const doneCount = quests.filter((q) => completed.includes(q.id)).length;

  return (
    <AppShell className="space-y-4">
      <div className="flex items-center gap-3">
        <div className="min-w-0 flex-1">
          <h1 className="font-display text-xl font-bold">{t("map.today")}</h1>
          <p className="flex items-center gap-1.5 text-xs text-muted-foreground">
            <Clock className="size-3.5" /> {t("map.expires")} · {doneCount}/{quests.length}
          </p>
        </div>
        <Select value={district.id} onValueChange={setDistrict}>
          <SelectTrigger className="h-10 w-auto min-w-32 rounded-full border-border bg-card text-sm font-semibold">
            <SelectValue />
          </SelectTrigger>
          <SelectContent className="rounded-2xl">
            {districts.map((d) => (
              <SelectItem key={d.id} value={d.id}>
                {loc(d.name)}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>

      <div className="surface-card relative h-[46vh] min-h-72 overflow-hidden rounded-3xl">
        <ClientOnly
          fallback={
            <div className="grid h-full place-items-center text-sm text-muted-foreground">
              …
            </div>
          }
        >
          <QuestMap
            district={district}
            quests={quests}
            completed={completed}
            onSelect={setSelected}
          />
        </ClientOnly>
      </div>

      <div className="space-y-3">
        {quests.map((q) => {
          const done = completed.includes(q.id);
          return (
            <button
              key={q.id}
              onClick={() => setSelected(q)}
              className="surface-card flex w-full items-center gap-3 rounded-3xl p-4 text-left transition-transform active:scale-[0.99]"
            >
              <span
                className={cn(
                  "grid size-11 shrink-0 place-items-center rounded-2xl border text-base font-extrabold",
                  diffClass[q.difficulty],
                )}
              >
                {done ? <Check className="size-5" /> : q.points}
              </span>
              <span className="min-w-0 flex-1">
                <span className="block truncate font-display font-bold">{loc(q.title)}</span>
                <span className="flex items-center gap-1 text-xs text-muted-foreground">
                  <MapPin className="size-3" />
                  {loc(q.place)} · {q.distanceKm} km
                </span>
              </span>
              <ChevronRight className="size-4 shrink-0 text-muted-foreground" />
            </button>
          );
        })}
        {doneCount === quests.length && (
          <div className="surface-card rounded-3xl p-5 text-center">
            <p className="font-display font-bold text-primary">{t("map.allDone")}</p>
            <p className="mt-1 text-sm text-muted-foreground">{t("map.comeBack")}</p>
          </div>
        )}
      </div>

      <QuestSheet quest={selected} onOpenChange={(o) => !o && setSelected(null)} />
    </AppShell>
  );
}
