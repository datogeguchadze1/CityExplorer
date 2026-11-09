import { Link } from "@tanstack/react-router";
import { Compass, Flame, Map, Trophy, User } from "lucide-react";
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

/** Page title on the left, streak and points on the right. */
export function TopBar({ title }: { title: string }) {
  const { t, pts } = useI18n();
  const { points, streak } = useProgress();

  return (
    <header className="sticky top-0 z-30 border-b border-border bg-background">
      <div className="mx-auto flex h-16 w-full max-w-3xl items-center justify-between gap-3 px-4">
        <h1 className="truncate font-display text-[22px] font-bold tracking-tight">{title}</h1>
        <div className="flex shrink-0 items-center gap-2">
          <span
            className="inline-flex h-9 items-center gap-1.5 rounded-full border border-border bg-card px-3 text-sm font-semibold"
            aria-label={`${streak} ${t("common.days")}`}
          >
            <Flame className="size-[18px] text-primary" aria-hidden />
            {streak} {t(streak === 1 ? "common.day" : "common.days")}
          </span>
          <span
            className="inline-flex h-9 items-center rounded-full bg-primary px-3.5 text-sm font-bold text-primary-foreground"
            aria-label={pts(points)}
          >
            {pts(points)}
          </span>
        </div>
      </div>
    </header>
  );
}

/** Four tabs, each an icon plus a word. */
export function BottomNav() {
  const { t } = useI18n();
  return (
    <nav
      aria-label="Main"
      className="sticky bottom-0 z-30 border-t border-border bg-sidebar pb-[env(safe-area-inset-bottom)]"
    >
      <div className="mx-auto grid w-full max-w-3xl grid-cols-4">
        {navItems.map(({ to, icon: Icon, key }) => (
          <Link
            key={to}
            to={to}
            activeOptions={{ exact: to === "/" }}
            className="flex h-[72px] flex-col items-center justify-center gap-1 text-xs font-medium text-muted-foreground transition-colors hover:text-foreground"
            activeProps={{ className: "!text-primary font-semibold", "aria-current": "page" }}
          >
            <Icon className="size-6" aria-hidden />
            {t(key)}
          </Link>
        ))}
      </div>
    </nav>
  );
}

export function AppShell({
  title,
  children,
  className,
}: {
  title: string;
  children: ReactNode;
  className?: string;
}) {
  return (
    <div className="flex min-h-screen flex-col bg-background">
      <TopBar title={title} />
      <main className={cn("mx-auto w-full max-w-3xl flex-1 px-4 py-5", className)}>{children}</main>
      <BottomNav />
    </div>
  );
}
