import { createFileRoute, Link } from "@tanstack/react-router";
import { Check, ChevronLeft, Lightbulb, MapPinned } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { useI18n } from "@/i18n";
import { cn } from "@/lib/utils";
import { useTour } from "@/state/tours";
import { formatMinutes } from "@/lib/format";

export const Route = createFileRoute("/tour/$slug")({
  head: () => ({ meta: [{ title: "Tour: Lantern" }] }),
  component: TourPage,
});

const KNOWN_CATEGORIES = [
  "landmark",
  "viewpoint",
  "art",
  "culture",
  "history",
  "nature",
  "food",
  "architecture",
];
const categoryKey = (category: string) =>
  (KNOWN_CATEGORIES.includes(category) ? `cat.${category}` : "cat.other") as "cat.other";

function TourPage() {
  const { slug } = Route.useParams();
  const { t } = useI18n();
  const tour = useTour(slug);

  return (
    <AppShell title={t("exp.title")}>
      <Link
        to="/explorer"
        className="-ml-1.5 mb-2 flex h-11 w-28 items-center gap-1 text-[15px] font-medium text-muted-foreground hover:text-foreground"
      >
        <ChevronLeft className="size-5" aria-hidden /> {t("common.back")}
      </Link>

      {tour.isLoading ? (
        <div role="status" aria-label={t("exp.loading")} className="space-y-3">
          {[0, 1, 2].map((i) => (
            <div key={i} className="h-28 animate-pulse rounded-[18px] bg-sidebar" />
          ))}
        </div>
      ) : tour.isError || !tour.data ? (
        <div className="rounded-2xl border border-border bg-card p-5 text-center">
          <p className="text-sm text-muted-foreground">{t("exp.notFound")}</p>
          <Link
            to="/explorer"
            className="mt-3 inline-flex h-11 items-center rounded-xl border border-border px-5 text-sm font-semibold hover:bg-secondary"
          >
            {t("exp.allTours")}
          </Link>
        </div>
      ) : (
        <TourBody tour={tour.data} />
      )}
    </AppShell>
  );
}

function TourBody({ tour }: { tour: NonNullable<ReturnType<typeof useTour>["data"]> }) {
  const { t, loc } = useI18n();
  const visited = tour.stops.filter((s) => s.visited).length;

  return (
    <>
      <h1 className="font-display text-[28px] font-bold leading-tight tracking-tight">
        {loc(tour.title)}
      </h1>
      <p className="mt-2 text-[15px] leading-relaxed text-muted-foreground">
        {loc(tour.description)}
      </p>
      <p className="mt-3 text-[13px] font-medium text-muted-foreground">
        {tour.stops.length} {t("exp.places")} ·{" "}
        {formatMinutes(tour.minutes, t("exp.hour"), t("exp.min"))}
        {visited > 0 && (
          <span className="text-easy">
            {" "}
            · {visited}/{tour.stops.length} {t("exp.visited")}
          </span>
        )}
      </p>
      <p className="mt-3 rounded-2xl border border-border bg-secondary/50 p-3.5 text-[13px] leading-relaxed text-muted-foreground">
        {t("exp.howItWorks")}
      </p>

      <ol className="mt-5 space-y-3">
        {tour.stops.map((stop) => {
          const p = stop.place;
          return (
            <li
              key={stop.position}
              className={cn(
                "rounded-[18px] border bg-card p-4",
                stop.visited ? "border-easy/50" : "border-border",
              )}
            >
              <div className="flex items-start gap-3">
                <span
                  className={cn(
                    "grid size-8 shrink-0 place-items-center rounded-full font-display text-sm font-bold",
                    stop.visited ? "bg-easy text-easy-foreground" : "bg-secondary",
                  )}
                  aria-label={stop.visited ? t("exp.visited") : undefined}
                >
                  {stop.visited ? (
                    <Check className="size-4" strokeWidth={3} aria-hidden />
                  ) : (
                    stop.position
                  )}
                </span>
                <div className="min-w-0 flex-1">
                  <h2 className="font-display text-[17px] font-semibold leading-snug">
                    {loc(p.title)}
                  </h2>
                  <p className="mt-0.5 text-xs font-medium text-muted-foreground">
                    {t(categoryKey(p.category))}
                  </p>
                  <p className="mt-2 text-sm leading-relaxed">{loc(p.description)}</p>
                  <p className="mt-2.5 flex items-start gap-2 text-[13px] leading-snug text-muted-foreground">
                    <Lightbulb className="mt-0.5 size-4 shrink-0 text-medium" aria-hidden />
                    {loc(p.hint)}
                  </p>
                  <a
                    href={`https://www.google.com/maps/search/?api=1&query=${p.lat},${p.lng}`}
                    target="_blank"
                    rel="noreferrer"
                    className="mt-3 inline-flex h-10 items-center gap-2 rounded-xl border border-border px-3.5 text-[13px] font-semibold transition-colors hover:bg-secondary"
                  >
                    <MapPinned className="size-4 text-primary" aria-hidden /> {t("exp.openMaps")}
                  </a>
                </div>
              </div>
            </li>
          );
        })}
      </ol>
    </>
  );
}
