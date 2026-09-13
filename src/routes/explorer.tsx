import { createFileRoute } from "@tanstack/react-router";
import { useState } from "react";
import { CreditCard, Lock, MapPin, Check } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { Button } from "@/components/ui/button";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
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
      { title: "ტურისტის რეჟიმი — Quest Tbilisi" },
      {
        name: "description",
        content: "3, 5 და 7-დღიანი მარშრუტები თბილისში ან დავალებების სრული კატალოგი.",
      },
      { property: "og:title", content: "ტურისტის რეჟიმი — Quest Tbilisi" },
      { property: "og:description", content: "მზა მარშრუტები ტურისტებისთვის და სრული კატალოგი." },
    ],
  }),
  component: ExplorerPage,
});

function ExplorerPage() {
  const { t, loc } = useI18n();
  const { unlocked, unlock } = useProgress();
  const [pending, setPending] = useState<{ id: string; price: number; label: string } | null>(null);
  const [paid, setPaid] = useState(false);

  const catalogueUnlocked = unlocked.includes("catalogue");

  return (
    <AppShell className="space-y-5">
      <div>
        <h1 className="font-display text-xl font-bold">{t("exp.title")}</h1>
        <p className="text-sm text-muted-foreground">{t("exp.subtitle")}</p>
      </div>

      <Tabs defaultValue="routes">
        <TabsList className="grid w-full grid-cols-2 rounded-2xl bg-secondary/70 p-1">
          <TabsTrigger value="routes" className="rounded-xl text-xs">
            {t("exp.routes")}
          </TabsTrigger>
          <TabsTrigger value="catalogue" className="rounded-xl text-xs">
            {t("exp.catalogue")}
          </TabsTrigger>
        </TabsList>

        <TabsContent value="routes" className="mt-4 space-y-3">
          {tourPacks.map((p) => {
            const on = unlocked.includes(p.id);
            return (
              <div key={p.id} className="surface-card rounded-3xl p-5">
                <div className="flex items-start gap-3">
                  <span className="text-3xl">{p.emoji}</span>
                  <div className="min-w-0 flex-1">
                    <p className="font-display font-bold">{loc(p.title)}</p>
                    <p className="text-xs text-muted-foreground">
                      {p.days} {t("common.days")} · {p.stops} {t("exp.stops")}
                    </p>
                  </div>
                  <span className="font-display text-lg font-extrabold text-primary">
                    {p.price}₾
                  </span>
                </div>
                <p className="mt-3 text-sm text-muted-foreground">{loc(p.description)}</p>
                <Button
                  disabled={on}
                  className={cn(
                    "mt-4 h-11 w-full rounded-2xl font-bold",
                    on
                      ? "bg-easy/15 text-easy"
                      : "bg-[image:var(--gradient-primary)] text-primary-foreground hover:opacity-90",
                  )}
                  onClick={() =>
                    setPending({ id: p.id, price: p.price, label: loc(p.title) })
                  }
                >
                  {on ? (
                    <>
                      <Check className="size-4" /> {t("exp.unlocked")}
                    </>
                  ) : (
                    t("exp.unlock")
                  )}
                </Button>
              </div>
            );
          })}
        </TabsContent>

        <TabsContent value="catalogue" className="mt-4 space-y-3">
          {!catalogueUnlocked && (
            <div className="surface-card rounded-3xl p-5 text-center">
              <Lock className="mx-auto size-5 text-primary" />
              <p className="mt-2 font-display font-bold">{t("exp.catalogueLocked")}</p>
              <p className="mt-1 text-sm text-muted-foreground">{t("exp.catalogueBlurb")}</p>
              <Button
                className="mt-4 h-11 w-full rounded-2xl bg-[image:var(--gradient-primary)] font-bold text-primary-foreground hover:opacity-90"
                onClick={() =>
                  setPending({
                    id: "catalogue",
                    price: cataloguePrice,
                    label: t("exp.catalogue"),
                  })
                }
              >
                {t("exp.unlock")} · {cataloguePrice}₾
              </Button>
            </div>
          )}
          <div className="grid gap-2">
            {allQuests.map((q) => {
              const district = districts.find((d) => d.id === q.districtId);
              return (
                <div
                  key={q.id}
                  className="surface-card flex items-center gap-3 rounded-2xl px-4 py-3"
                >
                  <span className="grid size-9 shrink-0 place-items-center rounded-xl bg-secondary text-sm font-bold text-primary">
                    {q.points}
                  </span>
                  <div className="min-w-0 flex-1">
                    <p
                      className={cn(
                        "truncate text-sm font-semibold",
                        !catalogueUnlocked && "blur-[5px] select-none",
                      )}
                    >
                      {loc(q.title)}
                    </p>
                    <p className="flex items-center gap-1 text-xs text-muted-foreground">
                      <MapPin className="size-3" />
                      {district ? loc(district.name) : ""}
                    </p>
                  </div>
                  {!catalogueUnlocked && <Lock className="size-4 text-muted-foreground" />}
                </div>
              );
            })}
          </div>
        </TabsContent>
      </Tabs>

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
            <DialogTitle className="font-display text-lg">{t("exp.demoPay")}</DialogTitle>
          </DialogHeader>
          {paid ? (
            <div className="py-6 text-center">
              <div className="animate-pop mx-auto grid size-16 place-items-center rounded-full bg-[image:var(--gradient-primary)]">
                <Check className="size-8 text-primary-foreground" />
              </div>
              <p className="mt-3 font-display font-bold">{t("exp.paid")}</p>
            </div>
          ) : (
            <>
              <div className="rounded-2xl border border-border/60 bg-background/40 p-4">
                <p className="text-sm font-semibold">{pending?.label}</p>
                <p className="mt-1 font-display text-2xl font-extrabold text-primary">
                  {pending?.price}₾
                </p>
              </div>
              <p className="text-xs text-muted-foreground">{t("exp.demoPayNote")}</p>
              <Button
                className="h-12 w-full rounded-2xl bg-[image:var(--gradient-primary)] text-base font-bold text-primary-foreground hover:opacity-90"
                onClick={() => {
                  if (pending) unlock(pending.id);
                  setPaid(true);
                }}
              >
                <CreditCard className="size-5" /> {t("exp.pay")}
              </Button>
            </>
          )}
        </DialogContent>
      </Dialog>
    </AppShell>
  );
}
