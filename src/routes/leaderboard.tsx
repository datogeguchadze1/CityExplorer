import { createFileRoute } from "@tanstack/react-router";
import { useMemo, useState } from "react";
import { ChevronRight, Trophy } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { players, prizes, seasonEndsAt, type Player } from "@/data/leaderboard";
import { districts } from "@/data/districts";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/leaderboard")({
  head: () => ({
    meta: [
      { title: "Ranking: Quest Tbilisi" },
      {
        name: "description",
        content: "City and district ranking, the season timer and prizes for the top 3.",
      },
      { property: "og:title", content: "Ranking: Quest Tbilisi" },
      { property: "og:description", content: "Who leads your district and all of Tbilisi." },
    ],
  }),
  component: RankingPage,
});

const initials = (name: string) =>
  name
    .split(" ")
    .slice(0, 2)
    .map((w) => w[0] ?? "")
    .join("")
    .toUpperCase();

const medal = [
  "bg-gold text-medium-foreground",
  "bg-silver text-background",
  "bg-bronze text-background",
];

function useCountdown() {
  const diff = Math.max(0, seasonEndsAt.getTime() - Date.now());
  return { d: Math.floor(diff / 86400000), h: Math.floor((diff % 86400000) / 3600000) };
}

function RankingPage() {
  const { t, loc, lang, pts } = useI18n();
  const { points, districtId } = useProgress();
  const { d } = useCountdown();
  const [scope, setScope] = useState<"city" | "district">("city");
  const [prizesOpen, setPrizesOpen] = useState(false);

  const list = useMemo(() => {
    const pool = scope === "city" ? players : players.filter((p) => p.districtId === districtId);
    return [...pool].sort((a, b) => b.points - a.points);
  }, [scope, districtId]);

  // Where "you" would sit among the players shown.
  const yourRank = points > 0 ? list.filter((p) => p.points > points).length + 1 : null;
  const yourDistrict = districts.find((x) => x.id === districtId);

  return (
    <AppShell title={t("lb.title")} className="pb-36">
      <div
        role="group"
        aria-label={t("lb.title")}
        className="grid grid-cols-2 gap-1 rounded-2xl border border-border bg-sidebar p-1"
      >
        {(
          [
            ["city", t("lb.city")],
            ["district", t("lb.district")],
          ] as const
        ).map(([key, label]) => (
          <button
            key={key}
            type="button"
            aria-pressed={scope === key}
            onClick={() => setScope(key)}
            className={cn(
              "h-11 rounded-xl text-[15px] transition-colors",
              scope === key ? "bg-secondary font-semibold" : "text-muted-foreground",
            )}
          >
            {label}
          </button>
        ))}
      </div>

      <button
        type="button"
        onClick={() => setPrizesOpen(true)}
        className="mt-3 flex w-full items-center gap-3 rounded-2xl border border-border bg-card px-3.5 py-3 text-left transition-colors hover:bg-secondary"
      >
        <Trophy className="size-6 shrink-0 text-gold" aria-hidden />
        <span className="min-w-0 flex-1">
          <span className="block text-sm font-semibold">{t("lb.prizeLine")}</span>
          <span className="mt-0.5 block text-[13px] text-muted-foreground">
            {t("lb.seasonEnds")} {d} {t("common.days")} · 1:{" "}
            {lang === "ka" ? prizes[0]!.ka : prizes[0]!.en}
          </span>
        </span>
        <ChevronRight className="size-5 shrink-0 text-muted-foreground" aria-hidden />
      </button>

      <h2 className="mb-2 mt-5 font-display text-base font-semibold text-muted-foreground">
        {t("lb.allTime")}
      </h2>

      <ol className="space-y-1.5">
        {list.map((p: Player, i) => {
          const dist = districts.find((x) => x.id === p.districtId);
          return (
            <li
              key={p.id}
              className={cn(
                "flex h-14 items-center gap-3 rounded-2xl px-3",
                i < 3 ? "bg-card" : "bg-sidebar",
              )}
            >
              {i < 3 ? (
                <span
                  className={cn(
                    "grid size-7 shrink-0 place-items-center rounded-full font-display text-sm font-bold",
                    medal[i],
                  )}
                >
                  {i + 1}
                </span>
              ) : (
                <span className="w-7 shrink-0 text-center font-display text-sm font-semibold text-muted-foreground">
                  {i + 1}
                </span>
              )}
              <span className="grid size-9 shrink-0 place-items-center rounded-full bg-secondary text-[13px] font-semibold">
                {initials(p.name)}
              </span>
              <span className="min-w-0 flex-1">
                <span className="block truncate text-[15px] font-semibold">{p.name}</span>
                <span className="block text-xs text-muted-foreground">
                  {dist ? loc(dist.name) : ""}
                </span>
              </span>
              <span className="text-[15px] font-bold">{pts(p.points)}</span>
            </li>
          );
        })}
      </ol>

      {/* your position, always visible above the tab bar */}
      <div className="pointer-events-none sticky bottom-[88px] z-20 mt-4">
        <div className="pointer-events-auto flex h-16 items-center gap-3 rounded-2xl border-2 border-primary bg-secondary px-3.5 shadow-[0_10px_24px_rgba(0,0,0,0.4)]">
          <span className="grid size-9 shrink-0 place-items-center rounded-full bg-primary text-[13px] font-bold text-primary-foreground">
            {t("lb.you")}
          </span>
          <span className="min-w-0 flex-1">
            <span className="block text-[15px] font-semibold">
              {t("lb.position")}
              {yourRank ? ` · #${yourRank}` : ""}
            </span>
            <span className="block text-xs text-muted-foreground">
              {yourRank ? (yourDistrict ? loc(yourDistrict.name) : "") : t("lb.joinHint")}
            </span>
          </span>
          <span className="text-[15px] font-bold">{pts(points)}</span>
        </div>
      </div>

      <Dialog open={prizesOpen} onOpenChange={setPrizesOpen}>
        <DialogContent className="surface-card max-w-sm rounded-3xl p-6">
          <DialogHeader>
            <DialogTitle className="font-display text-xl">{t("lb.prizes")}</DialogTitle>
          </DialogHeader>
          <p className="text-sm text-muted-foreground">
            {t("lb.seasonEnds")} {d} {t("common.days")}
          </p>
          <ul className="space-y-3">
            {prizes.map((p) => (
              <li key={p.rank} className="flex items-center gap-3 text-[15px]">
                <span
                  className={cn(
                    "grid size-7 shrink-0 place-items-center rounded-full font-display text-sm font-bold",
                    medal[p.rank - 1],
                  )}
                >
                  {p.rank}
                </span>
                {lang === "ka" ? p.ka : p.en}
              </li>
            ))}
          </ul>
        </DialogContent>
      </Dialog>
    </AppShell>
  );
}
