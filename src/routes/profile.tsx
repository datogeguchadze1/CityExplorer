import { createFileRoute, Link } from "@tanstack/react-router";
import { useState } from "react";
import { Award, Flame, Lock, User } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { NicknameDialog } from "@/components/NicknameDialog";
import { badgeIcons } from "@/components/QuestSheet";
import { Button } from "@/components/ui/button";
import { badges } from "@/data/badges";
import { cities } from "@/data/cities";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { useAuth } from "@/state/auth";
import { useNickname } from "@/state/nickname";
import { useIsAdmin } from "@/state/me";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/profile")({
  head: () => ({
    meta: [
      { title: "Profile: Lantern" },
      {
        name: "description",
        content: "Your points, streak, badges and settings in Lantern.",
      },
      { property: "og:title", content: "Profile: Lantern" },
      { property: "og:description", content: "Your points, streak, badges and kilometers walked." },
    ],
  }),
  component: ProfilePage,
});

function ProfilePage() {
  const { t, loc, lang, setLang, pts } = useI18n();
  const { points, streak, km, completed, cityId, setCity } = useProgress();
  const { user, signOut } = useAuth();
  const { nickname } = useNickname();
  const { isAdmin } = useIsAdmin();
  const [nickOpen, setNickOpen] = useState(false);

  const next = badges.find((b) => b.requiredPoints > points);
  const pct = next ? Math.min(100, Math.max(4, (points / next.requiredPoints) * 100)) : 100;

  const stats = [
    { label: t("profile.totalPoints"), value: points, flame: false },
    { label: t("profile.questsDone"), value: completed.length, flame: false },
    { label: t("profile.dayStreak"), value: streak, flame: true },
    { label: t("profile.distance"), value: km, flame: false },
  ];

  return (
    <AppShell title={t("profile.title")}>
      <section className="flex items-center gap-3.5 rounded-[18px] border border-border bg-card p-3.5">
        <span className="grid size-12 shrink-0 place-items-center rounded-full bg-secondary">
          <User className="size-6 text-muted-foreground" aria-hidden />
        </span>
        <div className="min-w-0 flex-1">
          <p className="truncate text-base font-semibold">
            {user ? (nickname ?? user.email ?? t("profile.guest")) : t("profile.guest")}
          </p>
          <p className="text-[13px] text-muted-foreground">
            {user ? t("profile.savedOnline") : t("profile.guestNote")}
          </p>
        </div>
        {user ? (
          <Button
            variant="outline"
            className="h-11 shrink-0 rounded-[14px] px-4"
            onClick={() => void signOut()}
          >
            {t("profile.signOut")}
          </Button>
        ) : (
          <Button
            asChild
            className="h-11 shrink-0 rounded-[14px] bg-primary px-4 font-semibold text-primary-foreground hover:bg-primary/90"
          >
            <Link to="/login">{t("profile.signIn")}</Link>
          </Button>
        )}
      </section>

      <dl className="mt-3 grid grid-cols-2 gap-2">
        {stats.map((s) => (
          <div key={s.label} className="rounded-2xl border border-border bg-card px-3.5 py-3">
            <dt className="text-[13px] text-muted-foreground">{s.label}</dt>
            <dd className="mt-0.5 flex items-center gap-1.5 font-display text-[26px] font-bold">
              {s.flame && <Flame className="size-[22px] text-primary" aria-hidden />}
              {s.value}
            </dd>
          </div>
        ))}
      </dl>

      <h2 className="mb-2 mt-5 font-display text-lg font-semibold">{t("profile.badges")}</h2>
      <div className="rounded-2xl border border-border bg-card px-3.5 py-3">
        {next ? (
          <>
            <div className="flex justify-between text-sm font-semibold">
              <span>
                {t("profile.next")}: {loc(next.name)}
              </span>
              <span className="font-medium text-muted-foreground">
                {points} / {pts(next.requiredPoints)}
              </span>
            </div>
            <div
              className="mt-2 h-2 rounded bg-sidebar"
              role="progressbar"
              aria-valuemin={0}
              aria-valuemax={next.requiredPoints}
              aria-valuenow={points}
            >
              <div className="h-2 rounded bg-primary" style={{ width: `${pct}%` }} />
            </div>
            <p className="mt-2 text-[13px] text-muted-foreground">{loc(next.description)}</p>
          </>
        ) : (
          <p className="text-sm font-semibold">{t("profile.allBadges")}</p>
        )}
      </div>

      <ul className="mt-2 grid grid-cols-3 gap-2">
        {badges.map((b) => {
          const unlocked = points >= b.requiredPoints;
          const Icon = badgeIcons[b.id] ?? Award;
          return (
            <li
              key={b.id}
              className={cn(
                "rounded-2xl border border-border px-1.5 py-2.5 text-center",
                unlocked ? "bg-card" : "bg-sidebar",
              )}
            >
              <span
                className={cn(
                  "mx-auto grid size-8 place-items-center rounded-full",
                  unlocked ? "bg-gold" : "bg-secondary",
                )}
              >
                {unlocked ? (
                  <Icon className="size-4 text-medium-foreground" aria-hidden />
                ) : (
                  <Lock className="size-4 text-muted-foreground" aria-label={t("common.locked")} />
                )}
              </span>
              <p className="mt-1.5 text-xs font-semibold leading-tight">{loc(b.name)}</p>
              <p className="text-xs text-muted-foreground">{pts(b.requiredPoints)}</p>
            </li>
          );
        })}
      </ul>

      <h2 className="mb-2 mt-5 font-display text-lg font-semibold">{t("profile.settings")}</h2>
      <div className="divide-y divide-border rounded-2xl border border-border bg-card">
        {user && (
          <button
            type="button"
            onClick={() => setNickOpen(true)}
            className="flex h-[52px] w-full items-center justify-between px-3.5 text-[15px] font-medium"
          >
            {t("profile.nickname")}
            <span className="text-sm text-muted-foreground">
              {nickname ?? t("profile.nickNotSet")}
            </span>
          </button>
        )}
        <button
          type="button"
          onClick={() => setLang(lang === "en" ? "ka" : "en")}
          className="flex h-[52px] w-full items-center justify-between px-3.5 text-[15px] font-medium"
        >
          {t("profile.language")}
          <span className="text-sm text-muted-foreground">
            {lang === "en" ? "English" : "ქართული"}
          </span>
        </button>
        <label className="flex h-[52px] items-center justify-between px-3.5 text-[15px] font-medium">
          {t("profile.myDistrict")}
          <select
            value={cityId}
            onChange={(e) => setCity(e.target.value)}
            className="h-9 rounded-lg border border-border bg-sidebar px-2 text-sm text-foreground"
          >
            {cities.map((d) => (
              <option key={d.id} value={d.id}>
                {loc(d.name)}
              </option>
            ))}
          </select>
        </label>
        {isAdmin && (
          <Link
            to="/admin/places"
            className="flex h-[52px] w-full items-center justify-between px-3.5 text-[15px] font-medium"
          >
            Manage places
            <span className="text-sm text-muted-foreground">Admin</span>
          </Link>
        )}
        {isAdmin && (
          <Link
            to="/admin/invites"
            className="flex h-[52px] w-full items-center justify-between px-3.5 text-[15px] font-medium"
          >
            Invite codes
            <span className="text-sm text-muted-foreground">Admin</span>
          </Link>
        )}
      </div>

      <NicknameDialog open={nickOpen} onOpenChange={setNickOpen} />
    </AppShell>
  );
}
