import { createFileRoute, Link } from "@tanstack/react-router";
import { Flame, Footprints, Star, Target } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { Button } from "@/components/ui/button";
import { badges } from "@/data/badges";
import { districts } from "@/data/districts";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { useAuth } from "@/state/auth";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/profile")({
  head: () => ({
    meta: [
      { title: "პროფილი — Quest Tbilisi" },
      {
        name: "description",
        content: "სტრიკის კალენდარი, ბეიჯების კოლექცია და შენი სტატისტიკა თამაშში.",
      },
      { property: "og:title", content: "პროფილი — Quest Tbilisi" },
      { property: "og:description", content: "შენი ქულები, სტრიკი, ბეიჯები და გავლილი კილომეტრები." },
    ],
  }),
  component: ProfilePage,
});

function ProfilePage() {
  const { t, loc, lang, setLang } = useI18n();
  const { points, streak, km, completed, days, districtId, reset } = useProgress();
  const { user, signOut } = useAuth();
  const district = districts.find((d) => d.id === districtId);

  const now = new Date();
  const daysInMonth = new Date(now.getFullYear(), now.getMonth() + 1, 0).getDate();
  const today = now.getDate();

  const stats = [
    { icon: Star, label: t("profile.totalPoints"), value: points },
    { icon: Target, label: t("profile.questsDone"), value: completed.length },
    { icon: Footprints, label: t("profile.distance"), value: km },
  ];

  return (
    <AppShell className="space-y-5">
      <div className="surface-card flex items-center gap-4 rounded-3xl p-5">
        <span className="grid size-16 place-items-center rounded-full bg-[image:var(--gradient-primary)] text-3xl">
          🎒
        </span>
        <div>
          <p className="font-display text-lg font-bold">{t("lb.you")}</p>
          <p className="text-sm text-muted-foreground">{district ? loc(district.name) : ""}</p>
          <p className="mt-1 inline-flex items-center gap-1.5 text-sm font-semibold text-primary">
            <Flame className="size-4" /> {streak} {t("common.days")}
          </p>
        </div>
      </div>

      <div className="grid grid-cols-3 gap-3">
        {stats.map((s) => (
          <div key={s.label} className="surface-card rounded-3xl p-4 text-center">
            <s.icon className="mx-auto size-4 text-primary" />
            <p className="mt-2 font-display text-xl font-extrabold">{s.value}</p>
            <p className="text-[11px] leading-tight text-muted-foreground">{s.label}</p>
          </div>
        ))}
      </div>

      <div className="surface-card rounded-3xl p-5">
        <p className="font-display font-bold">{t("profile.calendar")}</p>
        <div className="mt-3 grid grid-cols-7 gap-1.5">
          {Array.from({ length: daysInMonth }, (_, i) => i + 1).map((d) => (
            <span
              key={d}
              className={cn(
                "grid aspect-square place-items-center rounded-xl text-xs font-semibold",
                days.includes(d)
                  ? "bg-[image:var(--gradient-primary)] text-primary-foreground"
                  : "bg-secondary/60 text-muted-foreground",
                d === today && !days.includes(d) && "ring-1 ring-primary/60",
                d > today && "opacity-40",
              )}
            >
              {d}
            </span>
          ))}
        </div>
      </div>

      <div className="surface-card rounded-3xl p-5">
        <p className="font-display font-bold">{t("profile.badges")}</p>
        <div className="mt-3 grid grid-cols-3 gap-3">
          {badges.map((b) => {
            const unlocked = points >= b.requiredPoints;
            return (
              <div
                key={b.id}
                className={cn(
                  "rounded-2xl border border-border/60 p-3 text-center transition",
                  unlocked ? "bg-primary/10" : "bg-background/30 opacity-45 grayscale",
                )}
              >
                <p className="text-2xl">{b.icon}</p>
                <p className="mt-1 text-[11px] font-semibold leading-tight">{loc(b.name)}</p>
                <p className="mt-0.5 text-[10px] text-muted-foreground">
                  {b.requiredPoints} {t("common.points")}
                </p>
              </div>
            );
          })}
        </div>
      </div>

      <div className="mb-3 flex items-center gap-3 rounded-2xl border p-3 text-sm">
        {user ? (
          <>
            <span className="flex-1 truncate">{user.email}</span>
            <Button variant="outline" size="sm" onClick={() => void signOut()}>
              Sign out
            </Button>
          </>
        ) : (
          <>
            <span className="flex-1">Sign in to save your progress online</span>
            <Button asChild size="sm">
              <Link to="/login">Sign in</Link>
            </Button>
          </>
        )}
      </div>

      <div className="flex gap-3">
        <Button
          variant="secondary"
          className="h-11 flex-1 rounded-2xl"
          onClick={() => setLang(lang === "ka" ? "en" : "ka")}
        >
          {t("profile.language")}: {lang === "ka" ? "ქართული" : "English"}
        </Button>
        <Button variant="outline" className="h-11 flex-1 rounded-2xl" onClick={reset}>
          {t("profile.reset")}
        </Button>
      </div>
    </AppShell>
  );
}
