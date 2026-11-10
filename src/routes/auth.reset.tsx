import { useEffect, useState, type FormEvent } from "react";
import { createFileRoute, Link } from "@tanstack/react-router";
import { apiFetch, ApiError } from "@/lib/api";
import { useI18n } from "@/i18n";

export const Route = createFileRoute("/auth/reset")({
  head: () => ({ meta: [{ title: "Choose a new password: Lantern" }] }),
  component: ResetPasswordPage,
});

const field =
  "h-[52px] w-full rounded-2xl border border-border bg-card px-4 text-base text-foreground placeholder:text-muted-foreground focus-visible:border-primary focus-visible:outline-none";

/** The link in the reset email opens /auth/reset?email=...&token=...; the player picks a new password here. */
function ResetPasswordPage() {
  const { t } = useI18n();
  const [link, setLink] = useState<{ email: string; token: string } | null>(null);
  const [checked, setChecked] = useState(false);
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);

  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const email = params.get("email");
    const token = params.get("token");
    window.history.replaceState(null, "", window.location.pathname); // keep the token out of the address bar
    if (email && token) setLink({ email, token });
    setChecked(true);
  }, []);

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (!link) return;
    setError(null);
    try {
      await apiFetch("/api/auth/reset-password", {
        method: "POST",
        json: { email: link.email, token: link.token, newPassword: password },
      });
      setDone(true);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Something went wrong.");
    }
  }

  return (
    <main className="grid min-h-screen place-items-center bg-background px-6">
      <div className="w-full max-w-md">
        <h1 className="font-display text-[32px] font-bold tracking-tight">
          {t("auth.forgotTitle")}
        </h1>
        {!checked ? null : done ? (
          <>
            <p
              role="status"
              className="mt-6 rounded-2xl border border-border bg-secondary/50 p-4 text-[15px]"
            >
              {t("auth.resetDone")}
            </p>
            <Link
              to="/login"
              className="mt-4 inline-flex min-h-11 items-center font-semibold text-primary underline"
            >
              {t("auth.title")}
            </Link>
          </>
        ) : !link ? (
          <>
            <p role="alert" className="mt-6 text-sm text-destructive">
              {t("auth.linkBad")}
            </p>
            <Link
              to="/forgot"
              className="mt-4 inline-flex min-h-11 items-center font-semibold text-primary underline"
            >
              {t("auth.forgot")}
            </Link>
          </>
        ) : (
          <form onSubmit={submit} className="mt-6 flex flex-col gap-3.5">
            <label htmlFor="pw" className="text-sm font-medium">
              {t("auth.newPassword")}
            </label>
            <input
              id="pw"
              type="password"
              autoComplete="new-password"
              placeholder={t("auth.passwordHint")}
              minLength={6}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
              className={field}
            />
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
            <button
              type="submit"
              className="mt-1.5 h-[54px] rounded-2xl bg-primary font-display text-[17px] font-semibold text-primary-foreground transition-colors hover:bg-primary/90"
            >
              {t("auth.savePassword")}
            </button>
          </form>
        )}
      </div>
    </main>
  );
}
