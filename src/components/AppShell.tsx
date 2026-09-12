import { Link } from "@tanstack/react-router";
import { Flame, Map, Trophy, Compass, User, Languages } from "lucide-react";
import type { ReactNode } from "react";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { cn } from "@/lib/utils";

const navItems = [
  { to: "/", icon: Map, key: "nav.map" },
  { to: "/leaderboard", icon: Trophy, key: "nav.leaderboard" },
  { to: "/explorer", icon: Compass, key: "nav.explorer" },
  { to: "/profile", icon: User, key: "nav.profile" },
] as const;

export function TopBar() {
  const { t, lang, setLang } = useI18n();
  const { points, streak } = useProgress();

  return (
    <header className="sticky top-0 z-30 border-b border-border/60 bg-background/80 backdrop-blur-xl">
      <div className="mx-auto flex h-16 w-full max-w-3xl items-center gap-3 px-4">
        <Link to="/" className="font-display text-base font-bold tracking-tight text-foreground">
          {t("app.name")}
        </Link>
        <div className="ml-auto flex items-center gap-2">
          <span className="inline-flex items-center gap-1.5 rounded-full border border-border bg-card px-3 py-1.5 text-sm font-semibold text-foreground">
            <Flame className="size-4 text-primary" />
            {streak}
          </span>
          <span className="inline-flex items-center gap-1.5 rounded-full bg-[image:var(--gradient-primary)] px-3 py-1.5 text-sm font-bold text-primary-foreground shadow-[var(--shadow-glow)]">
            {points}
            <span className="text-xs font-medium opacity-80">{t("common.points")}</span>
          </span>
          <button
            onClick={() => setLang(lang === "ka" ? "en" : "ka")}
            aria-label="Language"
            className="inline-flex size-9 items-center justify-center rounded-full border border-border bg-card text-muted-foreground transition-colors hover:text-foreground"
          >
            <Languages className="size-4" />
          </button>
        </div>
      </div>
    </header>
  );
}

export function BottomNav() {
  const { t } = useI18n();
  return (
    <nav className="sticky bottom-0 z-30 border-t border-border/60 bg-background/90 backdrop-blur-xl">
      <div className="mx-auto flex w-full max-w-3xl items-stretch px-2 pb-[env(safe-area-inset-bottom)]">
        {navItems.map(({ to, icon: Icon, key }) => (
          <Link
            key={to}
            to={to}
            activeOptions={{ exact: to === "/" }}
            className="flex flex-1 flex-col items-center gap-1 py-3 text-muted-foreground transition-colors"
            activeProps={{ className: "!text-primary" }}
          >
            <Icon className="size-5" />
            <span className="text-[11px] font-medium">{t(key)}</span>
          </Link>
        ))}
      </div>
    </nav>
  );
}

export function AppShell({ children, className }: { children: ReactNode; className?: string }) {
  return (
    <div className="flex min-h-screen flex-col bg-[image:var(--gradient-night)]">
      <TopBar />
      <main className={cn("mx-auto w-full max-w-3xl flex-1 px-4 py-5", className)}>{children}</main>
      <BottomNav />
    </div>
  );
}
