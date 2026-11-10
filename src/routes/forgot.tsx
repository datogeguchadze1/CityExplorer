import { useState, type FormEvent } from "react";
import { createFileRoute, Link } from "@tanstack/react-router";
import { ChevronLeft } from "lucide-react";
import { apiFetch, ApiError } from "@/lib/api";
import { useI18n } from "@/i18n";

export const Route = createFileRoute("/forgot")({
  head: () => ({ meta: [{ title: "Reset password: Lantern" }] }),
  component: ForgotPasswordPage,
});

const field =
  "h-[52px] w-full rounded-2xl border border-border bg-card px-4 text-base text-foreground placeholder:text-muted-foreground focus-visible:border-primary focus-visible:outline-none";

function ForgotPasswordPage() {
  const { t } = useI18n();
  const [email, setEmail] = useState("");
  const [sent, setSent] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      await apiFetch("/api/auth/forgot-password", { method: "POST", json: { email } });
      setSent(true); // the same message whether or not the address has an account
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Something went wrong.");
    }
  }

  return (
    <main className="min-h-screen bg-background px-6 pb-6 pt-5">
      <div className="mx-auto w-full max-w-md">
        <Link
          to="/login"
          className="-ml-1.5 flex h-11 w-24 items-center gap-1 text-[15px] font-medium text-muted-foreground hover:text-foreground"
        >
          <ChevronLeft className="size-5" aria-hidden /> {t("common.back")}
        </Link>
        <h1 className="mt-9 font-display text-[32px] font-bold tracking-tight">
          {t("auth.forgotTitle")}
        </h1>
        <p className="mt-2 text-[15px] leading-relaxed text-muted-foreground">
          {t("auth.forgotBody")}
        </p>

        {sent ? (
          <p
            role="status"
            className="mt-8 rounded-2xl border border-border bg-secondary/50 p-4 text-[15px]"
          >
            {t("auth.forgotSent")}
          </p>
        ) : (
          <form onSubmit={submit} className="mt-8 flex flex-col gap-3.5">
            <label htmlFor="email" className="text-sm font-medium">
              {t("auth.email")}
            </label>
            <input
              id="email"
              type="email"
              autoComplete="email"
              placeholder="you@example.com"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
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
              {t("auth.sendLink")}
            </button>
          </form>
        )}
      </div>
    </main>
  );
}
