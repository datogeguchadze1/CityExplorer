import { createFileRoute, Link } from "@tanstack/react-router";
import { Compass } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { useI18n } from "@/i18n";

export const Route = createFileRoute("/explorer")({
  head: () => ({
    meta: [
      { title: "Tours: Lantern" },
      {
        name: "description",
        content: "Guided multi-day routes through Georgian cities, built from real places.",
      },
      { property: "og:title", content: "Tours: Lantern" },
      { property: "og:description", content: "Guided routes through the city, coming soon." },
    ],
  }),
  component: ToursPage,
});

/**
 * Tours will be free, ordered collections of real places. Until those places exist
 * we say so plainly instead of showing invented routes, stop counts or prices.
 */
function ToursPage() {
  const { t } = useI18n();

  return (
    <AppShell title={t("exp.title")}>
      <section className="mt-6 rounded-[18px] border border-border bg-card p-6 text-center">
        <span className="mx-auto grid size-14 place-items-center rounded-full bg-secondary">
          <Compass className="size-7 text-primary" aria-hidden />
        </span>
        <h2 className="mt-4 font-display text-xl font-semibold">{t("exp.soonTitle")}</h2>
        <p className="mt-2 text-[15px] leading-relaxed text-muted-foreground">
          {t("exp.soonBody")}
        </p>
        <Link
          to="/"
          className="mt-5 inline-flex h-[46px] items-center justify-center rounded-[14px] bg-primary px-6 text-[15px] font-semibold text-primary-foreground transition-colors hover:bg-primary/90"
        >
          {t("exp.soonCta")}
        </Link>
      </section>
    </AppShell>
  );
}
