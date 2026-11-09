import { useEffect, useState, type FormEvent } from "react";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { useI18n } from "@/i18n";
import { useNickname } from "@/state/nickname";

type Props = { open: boolean; onOpenChange: (open: boolean) => void };

/** Ask for the public nickname shown on the ranking. */
export function NicknameDialog({ open, onOpenChange }: Props) {
  const { t } = useI18n();
  const { nickname, save } = useNickname();
  const [value, setValue] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (open) {
      setValue(nickname ?? "");
      setError(null);
    }
  }, [open, nickname]);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    const result = await save(value);
    setBusy(false);
    if (result === null) return onOpenChange(false);
    setError(
      result === "taken"
        ? t("nick.taken")
        : result === "invalid"
          ? t("nick.invalid")
          : t("nick.error"),
    );
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="surface-card max-w-sm rounded-3xl p-6">
        <DialogHeader>
          <DialogTitle className="font-display text-xl">{t("nick.title")}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-3">
          <div>
            <label htmlFor="nickname" className="mb-1.5 block text-sm font-medium">
              {t("nick.label")}
            </label>
            <input
              id="nickname"
              value={value}
              onChange={(e) => setValue(e.target.value)}
              maxLength={20}
              autoComplete="off"
              autoFocus
              aria-describedby="nickname-hint"
              className="h-[52px] w-full rounded-2xl border border-border bg-card px-4 text-base text-foreground focus-visible:border-primary focus-visible:outline-none"
            />
            <p id="nickname-hint" className="mt-1.5 text-[13px] text-muted-foreground">
              {t("nick.hint")}
            </p>
          </div>
          {error && (
            <p role="alert" className="text-sm text-destructive">
              {error}
            </p>
          )}
          <button
            type="submit"
            disabled={busy}
            className="h-[52px] w-full rounded-2xl bg-primary font-display text-base font-semibold text-primary-foreground transition-colors hover:bg-primary/90 disabled:opacity-60"
          >
            {t("nick.save")}
          </button>
        </form>
      </DialogContent>
    </Dialog>
  );
}
