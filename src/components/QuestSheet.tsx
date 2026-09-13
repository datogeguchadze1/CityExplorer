import { useEffect, useRef, useState } from "react";
import { Camera, Check, Clock, MapPin, Sparkles, Loader2 } from "lucide-react";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Button } from "@/components/ui/button";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { badges } from "@/data/badges";
import type { Quest } from "@/data/quests";
import { cn } from "@/lib/utils";

type Props = {
  quest: Quest | null;
  onOpenChange: (open: boolean) => void;
};

const diffClass: Record<string, string> = {
  easy: "bg-easy/15 text-easy border-easy/30",
  medium: "bg-medium/15 text-medium border-medium/30",
  hard: "bg-hard/15 text-hard border-hard/30",
};

type Phase = "brief" | "verifying" | "done";

export function QuestSheet({ quest, onOpenChange }: Props) {
  const { t, loc } = useI18n();
  const { completeQuest, completed } = useProgress();
  const fileRef = useRef<HTMLInputElement | null>(null);
  const [phase, setPhase] = useState<Phase>("brief");
  const [step, setStep] = useState(0);
  const [reward, setReward] = useState<{ points: number; newBadge?: string | undefined } | null>(
    null,
  );

  useEffect(() => {
    if (quest) {
      setPhase("brief");
      setStep(0);
      setReward(null);
    }
  }, [quest]);

  useEffect(() => {
    if (phase !== "verifying" || !quest) return;
    if (step >= 3) {
      const r = completeQuest(quest.id);
      setReward(r);
      setPhase("done");
      return;
    }
    const id = window.setTimeout(() => setStep((s) => s + 1), 850);
    return () => window.clearTimeout(id);
  }, [phase, step, quest, completeQuest]);

  if (!quest) return null;

  const isDone = completed.includes(quest.id);
  const badge = reward?.newBadge ? badges.find((b) => b.id === reward.newBadge) : undefined;
  const steps = [
    { icon: MapPin, label: t("verify.location") },
    { icon: Clock, label: t("verify.time") },
    { icon: Sparkles, label: t("verify.photo") },
  ];

  return (
    <Dialog open={!!quest} onOpenChange={onOpenChange}>
      <DialogContent className="surface-card max-w-md rounded-3xl border-border/70 p-0">
        {phase === "brief" && (
          <div className="p-6">
            <DialogHeader className="space-y-3 text-left">
              <div className="flex flex-wrap items-center gap-2">
                <span
                  className={cn(
                    "rounded-full border px-3 py-1 text-xs font-bold",
                    diffClass[quest.difficulty],
                  )}
                >
                  {t(`diff.${quest.difficulty}` as "diff.easy")}
                </span>
                <span className="rounded-full bg-[image:var(--gradient-primary)] px-3 py-1 text-xs font-bold text-primary-foreground">
                  +{quest.points} {t("common.points")}
                </span>
                <span className="text-xs text-muted-foreground">
                  {quest.distanceKm} km {t("quest.away")}
                </span>
              </div>
              <DialogTitle className="font-display text-2xl leading-tight">
                {loc(quest.title)}
              </DialogTitle>
            </DialogHeader>
            <p className="mt-3 text-sm leading-relaxed text-muted-foreground">
              {loc(quest.description)}
            </p>
            <div className="mt-4 rounded-2xl border border-border/70 bg-background/40 p-3 text-sm">
              <p className="text-xs font-semibold uppercase tracking-wide text-primary">
                {t("quest.hint")}
              </p>
              <p className="mt-1 text-muted-foreground">{loc(quest.hint)}</p>
            </div>
            <p className="mt-3 flex items-center gap-1.5 text-xs text-muted-foreground">
              <MapPin className="size-3.5" /> {loc(quest.place)}
            </p>

            {isDone ? (
              <div className="mt-5 flex items-center justify-center gap-2 rounded-2xl border border-easy/30 bg-easy/10 py-3 text-sm font-semibold text-easy">
                <Check className="size-4" /> {t("quest.completed")}
              </div>
            ) : (
              <>
                <input
                  ref={fileRef}
                  type="file"
                  accept="image/*"
                  capture="environment"
                  className="hidden"
                  onChange={() => {
                    setPhase("verifying");
                    setStep(0);
                  }}
                />
                <Button
                  className="mt-5 h-12 w-full rounded-2xl bg-[image:var(--gradient-primary)] text-base font-bold text-primary-foreground shadow-[var(--shadow-glow)] hover:opacity-90"
                  onClick={() => fileRef.current?.click()}
                >
                  <Camera className="size-5" /> {t("quest.startProof")}
                </Button>
                <p className="mt-2 text-center text-[11px] text-muted-foreground">
                  {t("verify.cameraOnly")}
                </p>
              </>
            )}
          </div>
        )}

        {phase === "verifying" && (
          <div className="p-8">
            <DialogHeader>
              <DialogTitle className="text-center font-display text-xl">
                {t("verify.title")}
              </DialogTitle>
            </DialogHeader>
            <ul className="mt-6 space-y-3">
              {steps.map((s, i) => (
                <li
                  key={s.label}
                  className={cn(
                    "flex items-center gap-3 rounded-2xl border border-border/60 px-4 py-3 text-sm transition-opacity",
                    i > step && "opacity-35",
                  )}
                >
                  <s.icon className="size-4 text-primary" />
                  <span className="flex-1">{s.label}</span>
                  {i < step ? (
                    <Check className="size-4 text-easy" />
                  ) : i === step ? (
                    <Loader2 className="size-4 animate-spin text-primary" />
                  ) : null}
                </li>
              ))}
            </ul>
          </div>
        )}

        {phase === "done" && (
          <div className="p-8 text-center">
            <DialogHeader>
              <DialogTitle className="sr-only">{t("verify.success")}</DialogTitle>
            </DialogHeader>
            <div className="animate-pop mx-auto grid size-20 place-items-center rounded-full bg-[image:var(--gradient-primary)] shadow-[var(--shadow-glow)]">
              <Check className="size-10 text-primary-foreground" />
            </div>
            <p className="mt-4 font-display text-2xl font-bold">{t("verify.success")}</p>
            <p className="mt-1 text-sm text-muted-foreground">
              {t("verify.earned")}{" "}
              <span className="font-bold text-primary">
                +{reward?.points} {t("common.points")}
              </span>
            </p>
            {badge && (
              <div className="animate-pop mt-5 rounded-2xl border border-primary/30 bg-primary/10 p-4">
                <p className="text-xs font-semibold uppercase tracking-wide text-primary">
                  {t("verify.newBadge")}
                </p>
                <p className="mt-2 text-3xl">{badge.icon}</p>
                <p className="mt-1 text-sm font-semibold">{loc(badge.name)}</p>
              </div>
            )}
            <Button
              className="mt-6 h-12 w-full rounded-2xl bg-[image:var(--gradient-primary)] text-base font-bold text-primary-foreground hover:opacity-90"
              onClick={() => onOpenChange(false)}
            >
              {t("verify.continue")}
            </Button>
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
