import { createFileRoute, Link } from "@tanstack/react-router";
import { useMemo, useState } from "react";
import { Trophy } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { NicknameDialog } from "@/components/NicknameDialog";
import { useI18n } from "@/i18n";
import { useAuth } from "@/state/auth";
import { useLeaderboard, useLeaderboardInfo, type BoardScope } from "@/state/leaderboard";
import { useNickname } from "@/state/nickname";
import { useProgress } from "@/state/progress";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/leaderboard")({
  head: () => ({
    meta: [
      { title: "Ranking: Lantern" },
      {
        name: "description",
        content: "See who leads Tbilisi this week, this season and of all time.",
      },
      { property: "og:title", content: "Ranking: Lantern" },
      { property: "og:description", content: "Who leads Tbilisi this week and of all time." },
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

/** "9 Nov" from "2026-11-09" without any timezone surprises. */
function shortDate(iso: string, lang: "ka" | "en") {
  const [y, m, d] = iso.split("-").map(Number);
  return new Date(Date.UTC(y!, m! - 1, d!)).toLocaleDateString(lang === "ka" ? "ka-GE" : "en-GB", {
    day: "numeric",
    month: "short",
    timeZone: "UTC",
  });
}

function RankingPage() {
  const { t, lang, pts } = useI18n();
  const { user } = useAuth();
  const { points } = useProgress();
  const { nickname } = useNickname();
  const info = useLeaderboardInfo();
  const season = info.data?.season ?? null;
  const [picked, setPicked] = useState<BoardScope>("week");
  // The season tab only exists while a season is running; fall back to the week if it ended.
  const scope: BoardScope = picked === "season" && !season ? "week" : picked;
  const board = useLeaderboard(scope);
  const [nickOpen, setNickOpen] = useState(false);

  const list = useMemo(() => board.data ?? [], [board.data]);
  const myIndex = nickname
    ? list.findIndex((p) => p.nickname.toLowerCase() === nickname.toLowerCase())
    : -1;
  // Week and season boards show what you earned in that period; the all-time total is your profile total.
  const myPoints = scope === "all" ? points : myIndex >= 0 ? list[myIndex]!.points : 0;

  const tabs: [BoardScope, string][] = [
    ["week", t("lb.week")],
    ...(season ? ([["season", t("lb.season")]] as [BoardScope, string][]) : []),
    ["all", t("lb.allTimeTab")],
  ];

  return (
    <AppShell title={t("lb.title")} className="pb-36">
      <div
        role="group"
        aria-label={t("lb.title")}
        className={cn(
          "grid gap-1 rounded-2xl border border-border bg-sidebar p-1",
          tabs.length === 3 ? "grid-cols-3" : "grid-cols-2",
        )}
      >
        {tabs.map(([key, label]) => (
          <button
            key={key}
            type="button"
            aria-pressed={scope === key}
            onClick={() => setPicked(key)}
            className={cn(
              "h-11 rounded-xl text-[15px] transition-colors",
              scope === key ? "bg-secondary font-semibold" : "text-muted-foreground",
            )}
          >
            {label}
          </button>
        ))}
      </div>

      {scope === "season" && season ? (
        <div className="mt-4 rounded-2xl border border-border bg-card p-3.5">
          <p className="flex items-center gap-2 font-display text-base font-semibold">
            <Trophy className="size-4 text-gold" aria-hidden /> {season.name}
          </p>
          <p className="mt-1 text-[13px] text-muted-foreground">
            {shortDate(season.startsOn, lang)} – {shortDate(season.endsOn, lang)} ·{" "}
            {t("lb.daysLeft").replace("{n}", String(season.daysLeft))}
          </p>
          {season.prize && <p className="mt-2 text-sm">{season.prize}</p>}
        </div>
      ) : (
        <h2 className="mb-2 mt-5 font-display text-base font-semibold text-muted-foreground">
          {scope === "week" && info.data
            ? `${t("lb.weekHeading")} · ${shortDate(info.data.weekFrom, lang)} – ${shortDate(info.data.weekTo, lang)}`
            : scope === "week"
              ? t("lb.weekHeading")
              : t("lb.allTime")}
        </h2>
      )}

      <div className={cn(scope === "season" && season && "mt-3")}>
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
            {scope === "all" ? t("lb.empty") : t("lb.emptyPeriod")}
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
                    {p.streak > 0 && (
                      <span className="block text-xs text-muted-foreground">
                        {p.streak} {t(p.streak === 1 ? "common.day" : "common.days")}
                      </span>
                    )}
                  </span>
                  <span className="text-[15px] font-bold">{pts(p.points)}</span>
                </li>
              );
            })}
          </ol>
        )}
      </div>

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
                  {myPoints > 0 ? "" : t("lb.joinHint")}
                </span>
              </span>
              <span className="text-[15px] font-bold">{pts(myPoints)}</span>
            </>
          )}
        </div>
      </div>

      <NicknameDialog open={nickOpen} onOpenChange={setNickOpen} />
    </AppShell>
  );
}
