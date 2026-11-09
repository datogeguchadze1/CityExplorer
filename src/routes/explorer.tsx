import { createFileRoute } from "@tanstack/react-router";
import { useState } from "react";
import { Check, Clock, CreditCard, Lock, MapPin } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { cataloguePrice, tourPacks } from "@/data/tourPacks";
import { allQuests } from "@/data/quests";
import { districts } from "@/data/districts";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/explorer")({
  head: () => ({
    meta: [
      { title: "Tours: Quest Tbilisi" },
      {
        name: "description",
        content: "Guided 3, 5 and 7 day routes through Tbilisi, or the full quest catalogue.",
      },
      { property: "og:title", content: "Tours: Quest Tbilisi" },
      {
        property: "og:description",
        content: "Ready-made routes for visitors and a full catalogue.",
      },
    ],
  }),
  component: ToursPage,
});

function ToursPage() {
  const { t, loc } = useI18n();
  const { unlocked, unlock } = useProgress();
  const [tab, setTab] = useState<"tours" | "catalogue">("tours");
  const [pending, setPending] = useState<{ id: string; price: number; label: string } | null>(null);
  const [paid, setPaid] = useState(false);

  const catalogueUnlocked = unlocked.includes("catalogue");

  return (
    <AppShell title={t("exp.title")}>
      <p className="text-[15px] leading-relaxed text-muted-foreground">{t("exp.subtitle")}</p>

      <div
        role="group"
        aria-label={t("exp.title")}
        className="mt-4 grid grid-cols-2 gap-1 rounded-2xl border border-border bg-sidebar p-1"
      >
        {(
          [
            ["tours", t("exp.routes")],
            ["catalogue", t("exp.catalogue")],
          ] as const
        ).map(([key, label]) => (
          <button
            key={key}
            type="button"
            aria-pressed={tab === key}
            onClick={() => setTab(key)}
            className={cn(
              "h-11 rounded-xl text-[15px] transition-colors",
              tab === key ? "bg-secondary font-semibold" : "text-muted-foreground",
            )}
          >
            {label}
          </button>
        ))}
      </div>

      {tab === "tours" ? (
        <div className="mt-4 space-y-3">
          {tourPacks.map((p) => {
            const on = unlocked.includes(p.id);
            return (
              <article key={p.id} className="rounded-[18px] border border-border bg-card p-4">
                <div className="flex items-start justify-between gap-3">
                  <h2 className="font-display text-lg font-semibold leading-tight">
                    {loc(p.title)}
                  </h2>
                  <span className="whitespace-nowrap font-display text-lg font-bold text-primary">
                    {p.price}₾
                  </span>
                </div>
                <div className="mt-2 flex gap-3.5 text-[13px] text-muted-foreground">
                  <span className="inline-flex items-center gap-1.5">
                    <Clock className="size-3.5" aria-hidden /> {p.days} {t("common.days")}
                  </span>
                  <span className="inline-flex items-center gap-1.5">
                    <MapPin className="size-3.5" aria-hidden /> {p.stops} {t("exp.stops")}
                  </span>
                </div>
                <p className="mt-2 text-sm leading-snug">{loc(p.description)}</p>
                <Button
                  disabled={on}
                  className={cn(
                    "mt-3 h-[46px] w-full rounded-[14px] text-[15px] font-semibold",
                    on
                      ? "bg-easy/15 text-easy disabled:opacity-100"
                      : "border border-primary bg-transparent text-primary hover:bg-primary/10",
                  )}
                  onClick={() => setPending({ id: p.id, price: p.price, label: loc(p.title) })}
                >
                  {on ? (
                    <>
                      <Check className="size-4" aria-hidden /> {t("exp.unlocked")}
                    </>
                  ) : (
                    t("exp.unlock")
                  )}
                </Button>
              </article>
            );
          })}
        </div>
      ) : (
        <div className="mt-4 space-y-3">
          {!catalogueUnlocked && (
            <div className="rounded-[18px] border border-border bg-card p-5 text-center">
              <Lock className="mx-auto size-5 text-primary" aria-hidden />
              <h2 className="mt-2 font-display text-lg font-semibold">
                {t("exp.catalogueLocked")}
              </h2>
              <p className="mt-1 text-sm text-muted-foreground">{t("exp.catalogueBlurb")}</p>
              <Button
                className="mt-4 h-[46px] w-full rounded-[14px] bg-primary text-[15px] font-semibold text-primary-foreground hover:bg-primary/90"
                onClick={() =>
                  setPending({ id: "catalogue", price: cataloguePrice, label: t("exp.catalogue") })
                }
              >
                {t("exp.unlock")} · {cataloguePrice}₾
              </Button>
            </div>
          )}
          <ul className="grid gap-2">
            {allQuests.map((q) => {
              const district = districts.find((d) => d.id === q.districtId);
              return (
                <li
                  key={q.id}
                  className="flex items-center gap-3 rounded-2xl border border-border bg-card px-4 py-3"
                >
                  <span className="grid size-9 shrink-0 place-items-center rounded-full bg-secondary font-display text-sm font-bold text-primary">
                    {q.points}
                  </span>
                  <div className="min-w-0 flex-1">
                    <p
                      className={cn(
                        "truncate text-[15px] font-semibold",
                        !catalogueUnlocked && "select-none blur-[5px]",
                      )}
                    >
                      {loc(q.title)}
                    </p>
                    <p className="flex items-center gap-1 text-xs text-muted-foreground">
                      <MapPin className="size-3" aria-hidden />
                      {district ? loc(district.name) : ""}
                    </p>
                  </div>
                  {!catalogueUnlocked && (
                    <Lock
                      className="size-4 text-muted-foreground"
                      aria-label={t("common.locked")}
                    />
                  )}
                </li>
              );
            })}
          </ul>
        </div>
      )}

      <Dialog
        open={!!pending}
        onOpenChange={(o) => {
          if (!o) {
            setPending(null);
            setPaid(false);
          }
        }}
      >
        <DialogContent className="surface-card max-w-sm rounded-3xl p-6">
          <DialogHeader>
            <DialogTitle className="font-display text-xl">{t("exp.demoPay")}</DialogTitle>
          </DialogHeader>
          {paid ? (
            <div className="py-6 text-center">
              <span className="mx-auto grid size-16 place-items-center rounded-full bg-easy">
                <Check className="size-8 text-easy-foreground" aria-hidden />
              </span>
              <p className="mt-3 font-display text-lg font-semibold">{t("exp.paid")}</p>
            </div>
          ) : (
            <>
              <div className="rounded-2xl border border-border bg-secondary/50 p-4">
                <p className="text-sm font-semibold">{pending?.label}</p>
                <p className="mt-1 font-display text-2xl font-bold text-primary">
                  {pending?.price}₾
                </p>
              </div>
              <p className="text-sm text-muted-foreground">{t("exp.demoPayNote")}</p>
              <Button
                className="h-12 w-full gap-2 rounded-2xl bg-primary text-base font-semibold text-primary-foreground hover:bg-primary/90"
                onClick={() => {
                  if (pending) unlock(pending.id);
                  setPaid(true);
                }}
              >
                <CreditCard className="size-5" aria-hidden /> {t("exp.pay")}
              </Button>
            </>
          )}
        </DialogContent>
      </Dialog>
    </AppShell>
  );
}
