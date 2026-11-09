import { createFileRoute, Link } from "@tanstack/react-router";
import { useMemo, useState } from "react";
import { ChevronRight, Trophy } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { NicknameDialog } from "@/components/NicknameDialog";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { prizes, seasonEndsAt } from "@/data/leaderboard";
import { getCity } from "@/data/cities";
import { useI18n } from "@/i18n";
import { useAuth } from "@/state/auth";
import { useLeaderboard } from "@/state/leaderboard";
import { useNickname } from "@/state/nickname";
import { useProgress } from "@/state/progress";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/leaderboard")({
  head: () => ({
    meta: [
      { title: "Ranking: Lantern" },
      {
        name: "description",
        content: "City and overall ranking, the season timer and prizes for the top 3.",
      },
      { property: "og:title", content: "Ranking: Lantern" },
      { property: "og:description", content: "Who leads your city and every city." },
    ],
  }),
  component: RankingPage,
});

const initials = (name: string) =>
  name
    .split(" ")
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => Array.from(w)[0] ?? "")
    .join("")
    .toUpperCase();

const medal = [
  "bg-gold text-medium-foreground",
  "bg-silver text-background",
  "bg-bronze text-background",
];

function useCountdown() {
  const diff = Math.max(0, seasonEndsAt.getTime() - Date.now());
  return { d: Math.floor(diff / 86400000) };
}

function RankingPage() {
  const { t, loc, lang, pts } = useI18n();
  const { user } = useAuth();
  const { points, cityId } = useProgress();
  const { nickname } = useNickname();
  const board = useLeaderboard();
  const { d } = useCountdown();
  const [scope, setScope] = useState<"all" | "city">("all");
  const [prizesOpen, setPrizesOpen] = useState(false);
  const [nickOpen, setNickOpen] = useState(false);

  const list = useMemo(() => {
    const all = board.data ?? [];
    return scope === "all" ? all : all.filter((p) => p.city_id === cityId);
  }, [board.data, scope, cityId]);

  const myIndex = nickname
    ? list.findIndex((p) => p.nickname.toLowerCase() === nickname.toLowerCase())
    : -1;
  const yourCity = getCity(cityId);

  return (
    <AppShell title={t("lb.title")} className="pb-36">
      <div
        role="group"
        aria-label={t("lb.title")}
        className="grid grid-cols-2 gap-1 rounded-2xl border border-border bg-sidebar p-1"
      >
        {(
          [
            ["all", t("lb.city")],
            ["city", t("lb.district")],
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

      {board.isLoading ? (
        <div role="status" aria-label={t("lb.loading")} className="space-y-1.5">
          {[0, 1, 2, 3, 4].map((i) => (
            <div key={i} className="h-14 animate-pulse rounded-2xl bg-sidebar" />
          ))}
        </div>
      ) : board.isError ? (
        <div className="rounded-2xl border border-border bg-card p-5 text-center">
          <p className="text-sm text-muted-foreground">{t("lb.loadError")}</p>
          <button
            type="button"
            onClick={() => void board.refetch()}
            className="mt-3 h-11 rounded-xl border border-border px-5 text-sm font-semibold transition-colors hover:bg-secondary"
          >
            {t("lb.retry")}
          </button>
        </div>
      ) : list.length === 0 ? (
        <p className="rounded-2xl border border-dashed border-border px-4 py-6 text-center text-sm text-muted-foreground">
          {scope === "city" ? t("lb.emptyCity") : t("lb.empty")}
        </p>
      ) : (
        <ol className="space-y-1.5">
          {list.map((p, i) => {
            const mine = i === myIndex;
            return (
              <li
                key={p.nickname}
                aria-current={mine ? "true" : undefined}
                className={cn(
                  "flex h-14 items-center gap-3 rounded-2xl px-3",
                  i < 3 ? "bg-card" : "bg-sidebar",
                  mine && "border border-primary",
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
                  {initials(p.nickname)}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-[15px] font-semibold">{p.nickname}</span>
                  <span className="block text-xs text-muted-foreground">
                    {loc(getCity(p.city_id).name)}
                  </span>
                </span>
                <span className="text-[15px] font-bold">{pts(p.points)}</span>
              </li>
            );
          })}
        </ol>
      )}

      {/* your position, always visible above the tab bar */}
      <div className="pointer-events-none sticky bottom-[88px] z-20 mt-4">
        <div className="pointer-events-auto flex min-h-16 items-center gap-3 rounded-2xl border-2 border-primary bg-secondary px-3.5 py-2 shadow-[0_10px_24px_rgba(0,0,0,0.4)]">
          <span className="grid size-9 shrink-0 place-items-center rounded-full bg-primary text-[13px] font-bold text-primary-foreground">
            {t("lb.you")}
          </span>
          {!user ? (
            <>
              <span className="min-w-0 flex-1">
                <span className="block text-[15px] font-semibold">{t("lb.joinTitle")}</span>
                <span className="block text-xs text-muted-foreground">{t("lb.joinHintGuest")}</span>
              </span>
              <Link
                to="/login"
                className="inline-flex h-11 shrink-0 items-center rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground"
              >
                {t("profile.signIn")}
              </Link>
            </>
          ) : !nickname ? (
            <>
              <span className="min-w-0 flex-1">
                <span className="block text-[15px] font-semibold">{t("lb.chooseNick")}</span>
                <span className="block text-xs text-muted-foreground">
                  {t("lb.chooseNickHint")}
                </span>
              </span>
              <button
                type="button"
                onClick={() => setNickOpen(true)}
                className="inline-flex h-11 shrink-0 items-center rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground"
              >
                {t("lb.choose")}
              </button>
            </>
          ) : (
            <>
              <span className="min-w-0 flex-1">
                <span className="block truncate text-[15px] font-semibold">
                  {nickname}
                  {myIndex >= 0 ? ` · #${myIndex + 1}` : ""}
                </span>
                <span className="block text-xs text-muted-foreground">
                  {points > 0 ? loc(yourCity.name) : t("lb.joinHint")}
                </span>
              </span>
              <span className="text-[15px] font-bold">{pts(points)}</span>
            </>
          )}
        </div>
      </div>

      <NicknameDialog open={nickOpen} onOpenChange={setNickOpen} />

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
