import { createFileRoute } from "@tanstack/react-router";
import { useMemo } from "react";
import { Crown, Gift, Timer } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { players, prizes, seasonEndsAt, type Player } from "@/data/leaderboard";
import { districts } from "@/data/districts";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/leaderboard")({
  head: () => ({
    meta: [
      { title: "ლიდერბორდი — Quest Tbilisi" },
      {
        name: "description",
        content: "რაიონული და საქალაქო ლიდერბორდი, სეზონის ტაიმერი და ტოპ 3-ის პრიზები.",
      },
      { property: "og:title", content: "ლიდერბორდი — Quest Tbilisi" },
      { property: "og:description", content: "ვინ ლიდერობს შენს რაიონსა და მთელ თბილისში." },
    ],
  }),
  component: LeaderboardPage,
});

function useCountdown() {
  const diff = Math.max(0, seasonEndsAt.getTime() - Date.now());
  const d = Math.floor(diff / 86400000);
  const h = Math.floor((diff % 86400000) / 3600000);
  return { d, h };
}

function Row({ player, rank, you }: { player: Player; rank: number; you?: boolean }) {
  const { lang } = useI18n();
  const district = districts.find((x) => x.id === player.districtId);
  return (
    <div
      className={cn(
        "flex items-center gap-3 rounded-2xl border border-border/60 px-4 py-3",
        you ? "border-primary/50 bg-primary/10" : "bg-card/60",
      )}
    >
      <span className="w-6 text-center text-sm font-bold text-muted-foreground">{rank}</span>
      <span className="grid size-9 place-items-center rounded-full bg-secondary text-lg">
        {player.avatar}
      </span>
      <span className="min-w-0 flex-1">
        <span className="block truncate text-sm font-semibold">{player.name}</span>
        <span className="text-xs text-muted-foreground">
          {district ? district.name[lang] : ""}
        </span>
      </span>
      <span className="text-sm font-extrabold text-primary">{player.points}</span>
    </div>
  );
}

function Board({ list, you }: { list: Player[]; you: Player }) {
  const merged = useMemo(
    () => [...list, you].sort((a, b) => b.points - a.points),
    [list, you],
  );
  const top = merged.slice(0, 3);
  const rest = merged.slice(3);
  const medal = ["text-gold", "text-silver", "text-bronze"];

  return (
    <div className="space-y-3">
      <div className="grid grid-cols-3 gap-2">
        {[1, 0, 2].map((idx, i) => {
          const p = top[idx];
          if (!p) return <div key={i} />;
          return (
            <div
              key={p.id}
              className={cn(
                "surface-card flex flex-col items-center gap-1 rounded-3xl px-2 py-4",
                idx === 0 && "-mt-2 border-primary/40",
              )}
            >
              <Crown className={cn("size-4", medal[idx])} />
              <span className="text-2xl">{p.avatar}</span>
              <span className="w-full truncate text-center text-xs font-semibold">{p.name}</span>
              <span className="text-sm font-extrabold text-primary">{p.points}</span>
            </div>
          );
        })}
      </div>
      <div className="space-y-2">
        {rest.map((p, i) => (
          <Row key={p.id} player={p} rank={i + 4} you={p.id === "you"} />
        ))}
      </div>
    </div>
  );
}

function LeaderboardPage() {
  const { t, lang } = useI18n();
  const { points, districtId } = useProgress();
  const { d, h } = useCountdown();

  const you: Player = {
    id: "you",
    name: t("lb.you"),
    avatar: "🫵",
    districtId,
    points,
    weekPoints: points,
    streak: 0,
  };

  return (
    <AppShell className="space-y-5">
      <h1 className="font-display text-xl font-bold">{t("lb.title")}</h1>

      <div className="surface-card flex items-center gap-3 rounded-3xl p-4">
        <Timer className="size-5 text-primary" />
        <div className="flex-1">
          <p className="text-xs text-muted-foreground">{t("lb.seasonEnds")}</p>
          <p className="font-display text-lg font-bold">
            {d} {t("common.days")} {h}h
          </p>
        </div>
      </div>

      <Tabs defaultValue="district">
        <TabsList className="grid w-full grid-cols-3 rounded-2xl bg-secondary/70 p-1">
          <TabsTrigger value="district" className="rounded-xl text-xs">
            {t("lb.district")}
          </TabsTrigger>
          <TabsTrigger value="city" className="rounded-xl text-xs">
            {t("lb.city")}
          </TabsTrigger>
          <TabsTrigger value="week" className="rounded-xl text-xs">
            {t("lb.week")}
          </TabsTrigger>
        </TabsList>
        <TabsContent value="district" className="mt-4">
          <Board list={players.filter((p) => p.districtId === districtId)} you={you} />
        </TabsContent>
        <TabsContent value="city" className="mt-4">
          <Board list={players} you={you} />
        </TabsContent>
        <TabsContent value="week" className="mt-4">
          <Board
            list={players.map((p) => ({ ...p, points: p.weekPoints }))}
            you={{ ...you, points: you.weekPoints }}
          />
        </TabsContent>
      </Tabs>

      <div className="surface-card rounded-3xl p-5">
        <p className="flex items-center gap-2 font-display font-bold">
          <Gift className="size-4 text-primary" /> {t("lb.prizes")}
        </p>
        <ul className="mt-3 space-y-2">
          {prizes.map((p) => (
            <li key={p.rank} className="flex gap-3 text-sm">
              <span className="font-extrabold text-primary">#{p.rank}</span>
              <span className="text-muted-foreground">{lang === "ka" ? p.ka : p.en}</span>
            </li>
          ))}
        </ul>
      </div>
    </AppShell>
  );
}
