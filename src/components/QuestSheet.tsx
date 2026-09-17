import { useEffect, useRef, useState } from "react";
import {
  Camera,
  Check,
  Loader2,
  MapPin,
  RefreshCw,
  ShieldAlert,
  ShieldCheck,
  SmilePlus,
  X,
} from "lucide-react";
import { useServerFn } from "@tanstack/react-start";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Button } from "@/components/ui/button";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { useSubmissions, type SubmissionStatus } from "@/state/submissions";
import { badges } from "@/data/badges";
import { prepareImage } from "@/lib/image";
import { verifyQuestPhoto } from "@/lib/verify.functions";
import type { Quest } from "@/data/quests";
import { cn } from "@/lib/utils";

type Props = {
  quest: Quest | null;
  hasLocation: boolean;
  onOpenChange: (open: boolean) => void;
};

const diffClass: Record<string, string> = {
  easy: "bg-easy/15 text-easy border-easy/30",
  medium: "bg-medium/15 text-medium border-medium/30",
  hard: "bg-hard/15 text-hard border-hard/30",
};

type Shot = { dataUrl: string; hash: string };

export function QuestSheet({ quest, hasLocation, onOpenChange }: Props) {
  const { t, loc } = useI18n();
  const { completeQuest, completed } = useProgress();
  const { add, update, findDuplicate } = useSubmissions();
  const verify = useServerFn(verifyQuestPhoto);

  const photoRef = useRef<HTMLInputElement | null>(null);
  const selfieRef = useRef<HTMLInputElement | null>(null);

  const [photo, setPhoto] = useState<Shot | null>(null);
  const [selfie, setSelfie] = useState<Shot | null>(null);
  const [status, setStatus] = useState<SubmissionStatus | null>(null);
  const [verdict, setVerdict] = useState<{
    summary: string;
    reasons: string[];
    flags: string[];
    confidence: number;
  } | null>(null);
  const [reward, setReward] = useState<{ points: number; newBadge?: string | undefined } | null>(
    null,
  );

  const resetAll = () => {
    setPhoto(null);
    setSelfie(null);
    setStatus(null);
    setVerdict(null);
    setReward(null);
  };

  useEffect(() => {
    if (quest) resetAll();
  }, [quest]);

  if (!quest) return null;

  const isDone = completed.includes(quest.id);
  const badge = reward?.newBadge ? badges.find((b) => b.id === reward.newBadge) : undefined;

  const pick = async (file: File | undefined, kind: "photo" | "selfie") => {
    if (!file) return;
    const shot = await prepareImage(file);
    if (kind === "photo") setPhoto(shot);
    else setSelfie(shot);
  };

  const submit = async () => {
    if (!photo) return;
    const dup = findDuplicate(photo.hash, quest.id);
    const id = `${quest.id}-${Date.now()}`;
    setStatus("pending");
    setVerdict(null);
    add({
      id,
      questId: quest.id,
      questTitle: loc(quest.title),
      status: "pending",
      createdAt: Date.now(),
      hash: photo.hash,
      thumb: photo.dataUrl.slice(0, 0) || "",
      hasSelfie: !!selfie,
      hasLocation,
    });

    try {
      const res = await verify({
        data: {
          questTitle: loc(quest.title),
          questHint: loc(quest.hint),
          questPlace: loc(quest.place),
          hasLocation,
          duplicateHint: !!dup,
          photo: photo.dataUrl,
          ...(selfie ? { selfie: selfie.dataUrl } : {}),
        },
      });
      setVerdict(res);
      setStatus(res.status);
      update(id, {
        status: res.status,
        confidence: res.confidence,
        summary: res.summary,
        reasons: res.reasons,
        flags: res.flags,
      });
      if (res.status === "approved" && !isDone) setReward(completeQuest(quest.id));
    } catch {
      setStatus("error");
      update(id, { status: "error", summary: t("verify.errorBody") });
    }
  };

  const statusCard = () => {
    if (status === "approved") {
      return (
        <div className="mt-5 text-center">
          <div className="animate-pop mx-auto grid size-16 place-items-center rounded-full bg-[image:var(--gradient-primary)]">
            <Check className="size-8 text-primary-foreground" />
          </div>
          <p className="mt-3 font-display text-xl font-bold">{t("verify.success")}</p>
          {reward && (
            <p className="mt-1 text-sm text-muted-foreground">
              {t("verify.earned")}{" "}
              <span className="font-bold text-primary">
                +{reward.points} {t("common.points")}
              </span>
            </p>
          )}
          {badge && (
            <div className="animate-pop mt-4 rounded-2xl border border-primary/30 bg-primary/10 p-4">
              <p className="text-xs font-semibold uppercase tracking-wide text-primary">
                {t("verify.newBadge")}
              </p>
              <p className="mt-2 text-3xl">{badge.icon}</p>
              <p className="mt-1 text-sm font-semibold">{loc(badge.name)}</p>
            </div>
          )}
        </div>
      );
    }

    const tone =
      status === "rejected"
        ? "border-hard/40 bg-hard/10 text-hard"
        : status === "review"
          ? "border-medium/40 bg-medium/10 text-medium"
          : "border-border/60 bg-background/40 text-muted-foreground";

    return (
      <div className={cn("mt-5 rounded-2xl border p-4", tone)}>
        <p className="flex items-center gap-2 text-sm font-bold">
          {status === "rejected" ? (
            <X className="size-4" />
          ) : status === "review" ? (
            <ShieldAlert className="size-4" />
          ) : (
            <ShieldAlert className="size-4" />
          )}
          {status === "rejected"
            ? t("verify.rejected")
            : status === "review"
              ? t("verify.review")
              : t("verify.errorTitle")}
        </p>
        <p className="mt-1.5 text-xs leading-relaxed text-foreground/80">
          {verdict?.summary ?? t("verify.errorBody")}
        </p>
        {verdict?.reasons?.length ? (
          <ul className="mt-2 space-y-1 text-xs text-foreground/70">
            {verdict.reasons.map((r) => (
              <li key={r}>• {r}</li>
            ))}
          </ul>
        ) : null}
      </div>
    );
  };

  return (
    <Dialog open={!!quest} onOpenChange={onOpenChange}>
      <DialogContent className="surface-card max-h-[88dvh] max-w-md overflow-y-auto rounded-3xl border-border/70 p-0">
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

          {isDone && status !== "approved" ? (
            <div className="mt-5 flex items-center justify-center gap-2 rounded-2xl border border-easy/30 bg-easy/10 py-3 text-sm font-semibold text-easy">
              <Check className="size-4" /> {t("quest.completed")}
            </div>
          ) : (
            <>
              <input
                ref={photoRef}
                type="file"
                accept="image/*"
                capture="environment"
                className="hidden"
                onChange={(e) => void pick(e.target.files?.[0], "photo")}
              />
              <input
                ref={selfieRef}
                type="file"
                accept="image/*"
                capture="user"
                className="hidden"
                onChange={(e) => void pick(e.target.files?.[0], "selfie")}
              />

              {status !== "approved" && (
                <div className="mt-5 grid grid-cols-2 gap-3">
                  <ShotTile
                    label={t("verify.proofPhoto")}
                    icon={Camera}
                    shot={photo}
                    disabled={status === "pending"}
                    onClick={() => photoRef.current?.click()}
                  />
                  <ShotTile
                    label={t("verify.selfie")}
                    icon={SmilePlus}
                    shot={selfie}
                    disabled={status === "pending"}
                    onClick={() => selfieRef.current?.click()}
                  />
                </div>
              )}

              {status && statusCard()}

              {status === "pending" ? (
                <div className="mt-5 flex items-center justify-center gap-2 rounded-2xl border border-border/60 py-3 text-sm font-semibold text-muted-foreground">
                  <Loader2 className="size-4 animate-spin text-primary" />
                  {t("verify.aiChecking")}
                </div>
              ) : status === "approved" ? (
                <Button
                  className="mt-6 h-12 w-full rounded-2xl bg-[image:var(--gradient-primary)] text-base font-bold text-primary-foreground hover:opacity-90"
                  onClick={() => onOpenChange(false)}
                >
                  {t("verify.continue")}
                </Button>
              ) : status ? (
                <Button
                  variant="secondary"
                  className="mt-4 h-12 w-full rounded-2xl text-base font-bold"
                  onClick={() => {
                    setStatus(null);
                    setVerdict(null);
                    setPhoto(null);
                    setSelfie(null);
                  }}
                >
                  <RefreshCw className="size-4" /> {t("verify.retry")}
                </Button>
              ) : (
                <>
                  <Button
                    disabled={!photo}
                    className="mt-5 h-12 w-full rounded-2xl bg-[image:var(--gradient-primary)] text-base font-bold text-primary-foreground shadow-[var(--shadow-glow)] hover:opacity-90 disabled:opacity-40"
                    onClick={() => void submit()}
                  >
                    <ShieldCheck className="size-5" /> {t("verify.submit")}
                  </Button>
                  <p className="mt-2 text-center text-[11px] text-muted-foreground">
                    {t("verify.cameraOnly")}
                  </p>
                </>
              )}
            </>
          )}
        </div>
      </DialogContent>
    </Dialog>
  );
}

function ShotTile({
  label,
  icon: Icon,
  shot,
  disabled,
  onClick,
}: {
  label: string;
  icon: typeof Camera;
  shot: Shot | null;
  disabled: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      disabled={disabled}
      onClick={onClick}
      className="relative aspect-[4/5] overflow-hidden rounded-2xl border border-border/70 bg-background/40 text-xs font-semibold text-muted-foreground transition hover:border-primary/50 disabled:opacity-50"
    >
      {shot ? (
        <img src={shot.dataUrl} alt={label} className="size-full object-cover" />
      ) : (
        <span className="flex size-full flex-col items-center justify-center gap-2">
          <Icon className="size-6 text-primary" />
          {label}
        </span>
      )}
    </button>
  );
}
