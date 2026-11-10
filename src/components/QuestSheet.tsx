import { useEffect, useRef, useState } from "react";
import {
  Award,
  Camera,
  Check,
  Compass,
  Crown,
  Flame,
  Footprints,
  Lightbulb,
  Loader2,
  Map as MapIcon,
  MapPin,
  Moon,
  Mountain,
  RefreshCw,
  ShieldAlert,
  ShieldCheck,
  SmilePlus,
  Trophy,
  X,
  type LucideIcon,
} from "lucide-react";
import { Link } from "@tanstack/react-router";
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
  /** Quests still open today (after this one, once it is completed). */
  remaining: number;
  onOpenChange: (open: boolean) => void;
};

const diffChip: Record<string, string> = {
  easy: "bg-easy text-easy-foreground",
  medium: "bg-medium text-medium-foreground",
  hard: "bg-hard text-hard-foreground",
};

export const badgeIcons: Record<string, LucideIcon> = {
  "first-step": Footprints,
  explorer: Compass,
  "district-king": Crown,
  "night-owl": Moon,
  mountain: Mountain,
  legend: Trophy,
};

type Shot = { dataUrl: string; hash: string };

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
/** The translation key for a place category (anything unknown reads as "Place"). */
const categoryKey = (category: string) =>
  (KNOWN_CATEGORIES.includes(category) ? `cat.${category}` : "cat.other") as "cat.other";

export function QuestSheet({ quest, hasLocation, remaining, onOpenChange }: Props) {
  const { t, loc, pts } = useI18n();
  const { completeQuest, completed, points, streak } = useProgress();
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
  const BadgeIcon = badge ? (badgeIcons[badge.id] ?? Award) : Award;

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
      if (res.status === "approved" && !isDone) setReward(completeQuest(quest));
    } catch {
      setStatus("error");
      update(id, { status: "error", summary: t("verify.errorBody") });
    }
  };

  const retry = () => {
    setStatus(null);
    setVerdict(null);
    setPhoto(null);
    setSelfie(null);
  };

  // ---- success screen ----
  if (status === "approved") {
    return (
      <Dialog open onOpenChange={onOpenChange}>
        <DialogContent className="surface-card max-h-[92dvh] max-w-md overflow-y-auto rounded-3xl p-0">
          <div className="flex flex-col items-center p-6 text-center">
            <DialogHeader className="items-center space-y-0">
              <span className="grid size-24 place-items-center rounded-full bg-easy">
                <Check className="size-12 text-easy-foreground" strokeWidth={3} aria-hidden />
              </span>
              <DialogTitle className="mt-5 font-display text-3xl font-bold tracking-tight">
                {t("verify.success")}
              </DialogTitle>
            </DialogHeader>
            <p className="mt-2 text-[15px] leading-relaxed text-muted-foreground">
              {t("quest.accepted")} “{loc(quest.title)}”.
            </p>

            <div className="mt-6 w-full rounded-2xl border border-border bg-secondary/50 p-5">
              <p className="text-sm font-medium text-muted-foreground">{t("verify.earned")}</p>
              <p className="mt-1 font-display text-5xl font-bold leading-none text-primary">
                +{reward?.points ?? quest.points}{" "}
                <span className="text-xl font-semibold text-foreground">
                  {t((reward?.points ?? quest.points) === 1 ? "common.point" : "common.points")}
                </span>
              </p>
              <div className="my-4 h-px bg-border" />
              <dl className="grid grid-cols-2 gap-3 text-left">
                <div>
                  <dt className="text-[13px] text-muted-foreground">{t("profile.totalPoints")}</dt>
                  <dd className="mt-0.5 font-display text-xl font-bold">{pts(points)}</dd>
                </div>
                <div>
                  <dt className="text-[13px] text-muted-foreground">{t("common.streak")}</dt>
                  <dd className="mt-0.5 flex items-center gap-1.5 font-display text-xl font-bold">
                    <Flame className="size-5 text-primary" aria-hidden />
                    {streak} {t(streak === 1 ? "common.day" : "common.days")}
                  </dd>
                </div>
              </dl>
            </div>

            {badge && (
              <div className="mt-3 flex w-full items-center gap-3.5 rounded-2xl border border-border bg-secondary/50 p-3.5 text-left">
                <span className="grid size-12 shrink-0 place-items-center rounded-full bg-gold">
                  <BadgeIcon className="size-6 text-medium-foreground" aria-hidden />
                </span>
                <div>
                  <p className="text-xs font-semibold uppercase tracking-wider text-gold">
                    {t("verify.newBadge")}
                  </p>
                  <p className="text-base font-semibold">{loc(badge.name)}</p>
                  <p className="text-[13px] text-muted-foreground">{loc(badge.description)}</p>
                </div>
              </div>
            )}

            <p className="mt-4 text-sm text-muted-foreground">
              {remaining > 0
                ? t("quest.left").replace("{n}", String(remaining))
                : t("today.allDone")}
            </p>

            <Button
              className="mt-6 h-[54px] w-full rounded-2xl bg-primary font-display text-[17px] font-semibold text-primary-foreground hover:bg-primary/90"
              onClick={() => onOpenChange(false)}
            >
              {t("verify.nextQuest")}
            </Button>
            <Link
              to="/leaderboard"
              onClick={() => onOpenChange(false)}
              className="mt-1.5 flex h-11 items-center text-sm font-medium text-muted-foreground hover:text-foreground"
            >
              {t("verify.seeRanking")}
            </Link>
          </div>
        </DialogContent>
      </Dialog>
    );
  }

  // ---- details screen ----
  const tone =
    status === "rejected"
      ? "border-hard/50 bg-hard/10 text-hard"
      : status === "review"
        ? "border-medium/50 bg-medium/10 text-medium"
        : "border-border bg-secondary/50 text-muted-foreground";

  return (
    <Dialog open={!!quest} onOpenChange={onOpenChange}>
      <DialogContent className="surface-card max-h-[92dvh] max-w-md overflow-y-auto rounded-3xl p-0">
        <div className="p-5 pt-6">
          <DialogHeader className="space-y-3 text-left">
            <div className="flex flex-wrap items-center gap-2 pr-8">
              <span
                className={cn(
                  "inline-flex h-7 items-center rounded-full px-3 text-[13px] font-bold",
                  diffChip[quest.difficulty],
                )}
              >
                {t(`diff.${quest.difficulty}` as "diff.easy")}
              </span>
              <span className="inline-flex h-7 items-center rounded-full bg-secondary px-3 text-[13px] font-semibold">
                {pts(quest.points)}
              </span>
              <span className="inline-flex h-7 items-center rounded-full bg-secondary px-3 text-[13px] font-semibold">
                {quest.distanceKm} km {t("quest.away")}
              </span>
            </div>
            <DialogTitle className="font-display text-[28px] font-bold leading-tight tracking-tight">
              {loc(quest.title)}
            </DialogTitle>
          </DialogHeader>

          <p className="mt-2.5 flex items-center gap-2 text-sm text-muted-foreground">
            <MapPin className="size-[18px] text-primary" aria-hidden />{" "}
            {t(categoryKey(quest.category))}
          </p>
          <p className="mt-4 text-base leading-relaxed">{loc(quest.description)}</p>

          <div className="mt-4 flex items-start gap-3 rounded-2xl border border-border bg-secondary/50 p-3.5">
            <Lightbulb className="mt-0.5 size-5 shrink-0 text-medium" aria-hidden />
            <div>
              <p className="text-sm font-semibold">{t("quest.hint")}</p>
              <p className="mt-0.5 text-sm leading-snug text-muted-foreground">{loc(quest.hint)}</p>
            </div>
          </div>

          <Button
            type="button"
            variant="outline"
            className="mt-3 h-12 w-full gap-2 rounded-2xl text-[15px] font-semibold"
            onClick={() => onOpenChange(false)}
          >
            <MapIcon className="size-[18px]" aria-hidden /> {t("quest.showOnMap")}
          </Button>

          {isDone ? (
            <div className="mt-6 flex items-center justify-center gap-2 rounded-2xl border border-easy/40 bg-easy/10 py-3.5 text-sm font-semibold text-easy">
              <Check className="size-4" aria-hidden /> {t("quest.completed")}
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

              <h3 className="mt-6 font-display text-lg font-semibold">{t("quest.proofTitle")}</h3>
              <div className="mt-2.5 grid grid-cols-2 gap-3">
                <ShotTile
                  label={t("verify.proofPhoto")}
                  hint={t("quest.required")}
                  icon={Camera}
                  accent
                  shot={photo}
                  disabled={status === "pending"}
                  onClick={() => photoRef.current?.click()}
                />
                <ShotTile
                  label={t("verify.selfie")}
                  hint={t("quest.optional")}
                  icon={SmilePlus}
                  shot={selfie}
                  disabled={status === "pending"}
                  onClick={() => selfieRef.current?.click()}
                />
              </div>
              <p className="mt-2.5 text-[13px] leading-snug text-muted-foreground">
                {t("verify.cameraOnly")}
              </p>

              {(status === "rejected" || status === "review" || status === "error") && (
                <div className={cn("mt-4 rounded-2xl border p-4", tone)}>
                  <p className="flex items-center gap-2 text-sm font-bold">
                    {status === "rejected" ? (
                      <X className="size-4" aria-hidden />
                    ) : (
                      <ShieldAlert className="size-4" aria-hidden />
                    )}
                    {status === "rejected"
                      ? t("verify.rejected")
                      : status === "review"
                        ? t("verify.review")
                        : t("verify.errorTitle")}
                  </p>
                  <p className="mt-1.5 text-sm leading-relaxed text-foreground/85">
                    {verdict?.summary ?? t("verify.errorBody")}
                  </p>
                  {verdict?.reasons?.length ? (
                    <ul className="mt-2 space-y-1 text-sm text-foreground/75">
                      {verdict.reasons.map((r) => (
                        <li key={r}>• {r}</li>
                      ))}
                    </ul>
                  ) : null}
                </div>
              )}

              {status === "pending" ? (
                <div className="mt-5 flex h-[54px] items-center justify-center gap-2 rounded-2xl border border-border text-sm font-semibold text-muted-foreground">
                  <Loader2 className="size-4 animate-spin text-primary" aria-hidden />
                  {t("verify.aiChecking")}
                </div>
              ) : status ? (
                <Button
                  variant="secondary"
                  className="mt-4 h-[54px] w-full gap-2 rounded-2xl text-base font-semibold"
                  onClick={retry}
                >
                  <RefreshCw className="size-4" aria-hidden /> {t("verify.retry")}
                </Button>
              ) : (
                <Button
                  disabled={!photo}
                  className="mt-5 h-[54px] w-full gap-2.5 rounded-2xl bg-primary font-display text-[17px] font-semibold text-primary-foreground hover:bg-primary/90 disabled:bg-secondary disabled:text-muted-foreground disabled:opacity-100"
                  onClick={() => void submit()}
                >
                  <ShieldCheck className="size-5" aria-hidden />
                  {t("quest.submitFor")
                    .replace("{n} pts", pts(quest.points))
                    .replace("{n}", String(quest.points))}
                </Button>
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
  hint,
  icon: Icon,
  accent,
  shot,
  disabled,
  onClick,
}: {
  label: string;
  hint: string;
  icon: LucideIcon;
  accent?: boolean;
  shot: Shot | null;
  disabled: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      disabled={disabled}
      onClick={onClick}
      className={cn(
        "relative h-32 overflow-hidden rounded-2xl border-2 border-dashed bg-sidebar text-sm font-semibold transition-colors hover:bg-secondary disabled:opacity-50",
        accent ? "border-primary" : "border-border",
      )}
    >
      {shot ? (
        <img src={shot.dataUrl} alt={label} className="size-full object-cover" />
      ) : (
        <span className="flex size-full flex-col items-center justify-center gap-1.5 px-2 text-center">
          <Icon
            className={cn("size-7", accent ? "text-primary" : "text-muted-foreground")}
            aria-hidden
          />
          {label}
          <span className="text-xs font-medium text-muted-foreground">{hint}</span>
        </span>
      )}
    </button>
  );
}
