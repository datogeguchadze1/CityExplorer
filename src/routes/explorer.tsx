import { createFileRoute, Link } from "@tanstack/react-router";
import { ChevronRight, Clock, Compass, MapPin } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { useI18n } from "@/i18n";
import { formatMinutes } from "@/lib/format";
import { useTours } from "@/state/tours";

export const Route = createFileRoute("/explorer")({
  head: () => ({
    meta: [
      { title: "Tours: Lantern" },
      {
        name: "description",
        content: "Free walking tours through Tbilisi, built from real places.",
      },
      { property: "og:title", content: "Tours: Lantern" },
      { property: "og:description", content: "Free walking tours through Tbilisi." },
    ],
  }),
  component: ToursPage,
});

function ToursPage() {
  const { t, loc } = useI18n();
  const tours = useTours();

  return (
    <AppShell title={t("exp.title")}>
      <p className="text-[15px] leading-relaxed text-muted-foreground">{t("exp.intro")}</p>

      {tours.isLoading ? (
        <div role="status" aria-label={t("exp.loading")} className="mt-5 space-y-3">
          {[0, 1, 2].map((i) => (
            <div key={i} className="h-32 animate-pulse rounded-[18px] bg-sidebar" />
          ))}
        </div>
      ) : tours.isError ? (
        <div className="mt-5 rounded-2xl border border-border bg-card p-5 text-center">
          <p className="text-sm text-muted-foreground">{t("exp.loadError")}</p>
          <button
            type="button"
            onClick={() => void tours.refetch()}
            className="mt-3 h-11 rounded-xl border border-border px-5 text-sm font-semibold transition-colors hover:bg-secondary"
          >
            {t("lb.retry")}
          </button>
        </div>
      ) : (tours.data ?? []).length === 0 ? (
        <section className="mt-6 rounded-[18px] border border-border bg-card p-6 text-center">
          <span className="mx-auto grid size-14 place-items-center rounded-full bg-secondary">
            <Compass className="size-7 text-primary" aria-hidden />
          </span>
          <h2 className="mt-4 font-display text-xl font-semibold">{t("exp.soonTitle")}</h2>
          <p className="mt-2 text-[15px] leading-relaxed text-muted-foreground">
            {t("exp.soonBody")}
          </p>
        </section>
      ) : (
        <ul className="mt-5 space-y-3">
          {tours.data!.map((tour) => {
            const pct = tour.stopCount > 0 ? (tour.visitedCount / tour.stopCount) * 100 : 0;
            return (
              <li key={tour.slug}>
                <Link
                  to="/tour/$slug"
                  params={{ slug: tour.slug }}
                  className="block rounded-[18px] border border-border bg-card p-4 transition-colors hover:bg-secondary/60"
                >
                  <div className="flex items-start gap-3">
                    <div className="min-w-0 flex-1">
                      <h2 className="font-display text-lg font-semibold leading-snug">
                        {loc(tour.title)}
                      </h2>
                      <p className="mt-1.5 line-clamp-3 text-sm leading-relaxed text-muted-foreground">
                        {loc(tour.description)}
                      </p>
                    </div>
                    <ChevronRight
                      className="mt-1 size-5 shrink-0 text-muted-foreground"
                      aria-hidden
                    />
                  </div>
                  <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-1 text-[13px] font-medium text-muted-foreground">
                    <span className="inline-flex items-center gap-1.5">
                      <MapPin className="size-4 text-primary" aria-hidden />
                      {tour.stopCount} {t("exp.places")}
                    </span>
                    <span className="inline-flex items-center gap-1.5">
                      <Clock className="size-4 text-primary" aria-hidden />
                      {formatMinutes(tour.minutes, t("exp.hour"), t("exp.min"))}
                    </span>
                    {tour.visitedCount > 0 && (
                      <span className="text-easy">
                        {tour.visitedCount}/{tour.stopCount} {t("exp.visited")}
                      </span>
                    )}
                  </div>
                  {tour.visitedCount > 0 && (
                    <div className="mt-2.5 h-1.5 overflow-hidden rounded-full bg-secondary">
                      <div className="h-full rounded-full bg-easy" style={{ width: `${pct}%` }} />
                    </div>
                  )}
                </Link>
              </li>
            );
          })}
        </ul>
      )}
    </AppShell>
  );
}
