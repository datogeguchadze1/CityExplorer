import { useEffect, useState, type FormEvent } from "react";
import { createFileRoute, Link, useNavigate } from "@tanstack/react-router";
import { ChevronLeft, MailCheck } from "lucide-react";
import { useQuery } from "@tanstack/react-query";
import { apiFetch, type AuthOptions } from "@/lib/api";
import { useAuth } from "@/state/auth";
import { useI18n } from "@/i18n";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/login")({
  head: () => ({ meta: [{ title: "Sign in: Lantern" }] }),
  component: LoginPage,
});

const field =
  "h-[52px] w-full rounded-2xl border border-border bg-card px-4 text-base text-foreground placeholder:text-muted-foreground focus-visible:border-primary focus-visible:outline-none";

function LoginPage() {
  const { t } = useI18n();
  const { signInWithEmail, signUpWithEmail, signInWithGoogle } = useAuth();
  const navigate = useNavigate();
  const [mode, setMode] = useState<"in" | "up">("in");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [invite, setInvite] = useState("");
  const [error, setError] = useState<string | null>(null);
  // While the beta is closed, creating an account needs an invite code.
  const options = useQuery({
    queryKey: ["auth-options"],
    queryFn: () => apiFetch<AuthOptions>("/api/auth/options"),
    staleTime: 5 * 60_000,
  });
  const inviteRequired = options.data?.inviteRequired === true;
  // Set once the account exists but its email still has to be confirmed.
  const [pendingEmail, setPendingEmail] = useState<string | null>(null);
  const [resent, setResent] = useState(false);

  // The server sends the player back here with #error=google when Google sign-in did not complete.
  useEffect(() => {
    if (window.location.hash === "#error=google") {
      setError(t("auth.googleFailed"));
      window.history.replaceState(null, "", window.location.pathname);
    } else if (window.location.hash === "#error=invite") {
      setError(t("auth.inviteNeeded"));
      window.history.replaceState(null, "", window.location.pathname);
    }
  }, [t]);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    const result =
      mode === "in"
        ? await signInWithEmail(email, password)
        : await signUpWithEmail(email, password, invite);
    if (result.needsConfirmation) {
      setResent(false);
      return setPendingEmail(email);
    }
    if (result.error) return setError(result.error);
    void navigate({ to: "/" }); // signing up also signs in
  }

  async function resend() {
    if (!pendingEmail) return;
    await apiFetch("/api/auth/resend-confirmation", {
      method: "POST",
      json: { email: pendingEmail },
    }).catch(() => undefined);
    setResent(true);
  }

  if (pendingEmail) {
    return (
      <main className="grid min-h-screen place-items-center bg-background px-6">
        <div className="w-full max-w-md text-center">
          <span className="mx-auto grid size-16 place-items-center rounded-full bg-secondary">
            <MailCheck className="size-8 text-primary" aria-hidden />
          </span>
          <h1 className="mt-6 font-display text-[28px] font-bold tracking-tight">
            {t("auth.checkEmail")}
          </h1>
          <p className="mt-3 text-[15px] leading-relaxed text-muted-foreground">
            {t("auth.checkEmailBody").replace("{email}", pendingEmail)}
          </p>
          <button
            type="button"
            onClick={() => void resend()}
            disabled={resent}
            className="mt-6 h-[52px] w-full rounded-2xl border border-border bg-card text-base font-semibold transition-colors hover:bg-secondary disabled:opacity-60"
          >
            {resent ? t("auth.resent") : t("auth.resend")}
          </button>
          <button
            type="button"
            onClick={() => {
              setPendingEmail(null);
              setMode("in");
            }}
            className="mt-2 flex h-11 w-full items-center justify-center text-sm font-medium text-muted-foreground hover:text-foreground"
          >
            {t("auth.backToSignIn")}
          </button>
        </div>
      </main>
    );
  }

  return (
    <main className="min-h-screen bg-background px-6 pb-6 pt-5">
      <div className="mx-auto flex min-h-[calc(100vh-2.75rem)] w-full max-w-md flex-col">
        <Link
          to="/welcome"
          className="-ml-1.5 flex h-11 w-24 items-center gap-1 text-[15px] font-medium text-muted-foreground hover:text-foreground"
        >
          <ChevronLeft className="size-5" aria-hidden /> {t("common.back")}
        </Link>

        <div className="mt-9">
          <img src="/favicon.svg" alt="" className="size-12 rounded-xl" />
          <h1 className="mt-5 font-display text-[32px] font-bold tracking-tight">
            {mode === "in" ? t("auth.title") : t("auth.create")}
          </h1>
          <p className="mt-2 text-[15px] leading-relaxed text-muted-foreground">
            {t("auth.blurb")}
          </p>
        </div>

        <button
          type="button"
          onClick={async () => {
            if (mode === "up" && inviteRequired && !invite.trim())
              return setError(t("auth.inviteFirst"));
            setError(await signInWithGoogle(invite));
          }}
          className="mt-8 flex h-[54px] items-center justify-center gap-3 rounded-2xl border border-border bg-card text-base font-semibold transition-colors hover:bg-secondary"
        >
          <svg width="20" height="20" viewBox="0 0 24 24" aria-hidden="true">
            <path
              fill="currentColor"
              d="M21.6 12.2c0-.7-.1-1.4-.2-2H12v3.8h5.4a4.6 4.6 0 0 1-2 3v2.5h3.2c1.9-1.7 3-4.3 3-7.3zM12 22c2.7 0 5-.9 6.6-2.4l-3.2-2.5c-.9.6-2 1-3.4 1-2.6 0-4.8-1.8-5.6-4.1H3.1v2.6A10 10 0 0 0 12 22zM6.4 13.9a6 6 0 0 1 0-3.8V7.5H3.1a10 10 0 0 0 0 9zM12 6c1.5 0 2.8.5 3.8 1.5l2.9-2.9A10 10 0 0 0 3.1 7.5l3.3 2.6C7.200 7.800 9.400 6 12 6z"
            />
          </svg>
          {t("auth.google")}
        </button>

        <div className="my-5 flex items-center gap-3 text-[13px] text-muted-foreground">
          <span className="h-px flex-1 bg-border" />
          {t("auth.or")}
          <span className="h-px flex-1 bg-border" />
        </div>

        <form onSubmit={submit} className="flex flex-col gap-3.5">
          <div>
            <label htmlFor="email" className="mb-1.5 block text-sm font-medium">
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
          </div>
          <div>
            <label htmlFor="pw" className="mb-1.5 block text-sm font-medium">
              {t("auth.password")}
            </label>
            <input
              id="pw"
              type="password"
              autoComplete={mode === "in" ? "current-password" : "new-password"}
              placeholder={t("auth.passwordHint")}
              minLength={6}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
              className={field}
            />
          </div>
          {mode === "up" && inviteRequired && (
            <div>
              <label htmlFor="invite" className="mb-1.5 block text-sm font-medium">
                {t("auth.invite")}
              </label>
              <input
                id="invite"
                autoComplete="off"
                autoCapitalize="characters"
                placeholder="XXXX-XXXX"
                value={invite}
                onChange={(e) => setInvite(e.target.value)}
                // Not "required" in the browser: the server decides (the owner's own address needs no code), and a missing
                // code for anyone else comes back as a clear message instead of a browser bubble that is easy to miss.
                className={cn(field, "font-mono uppercase tracking-widest")}
              />
              <p className="mt-1.5 text-[13px] text-muted-foreground">{t("auth.inviteHint")}</p>
            </div>
          )}
          {mode === "in" && (
            <Link
              to="/forgot"
              className="-mt-1 inline-flex min-h-9 items-center self-start text-sm font-medium text-primary hover:underline"
            >
              {t("auth.forgot")}
            </Link>
          )}
          {error && (
            <p role="alert" className="text-sm text-destructive">
              {error}
            </p>
          )}
          <button
            type="submit"
            className="mt-1.5 h-[54px] rounded-2xl bg-primary font-display text-[17px] font-semibold text-primary-foreground transition-colors hover:bg-primary/90"
          >
            {mode === "in" ? t("auth.title") : t("auth.signUp")}
          </button>
        </form>

        <div className="flex-1" />

        <div className="mt-6 text-center text-sm text-muted-foreground">
          {mode === "in" ? t("auth.noAccount") : t("auth.haveAccount")}{" "}
          <button
            type="button"
            onClick={() => setMode(mode === "in" ? "up" : "in")}
            className="inline-flex min-h-11 items-center font-semibold text-primary underline"
          >
            {mode === "in" ? t("auth.create") : t("auth.title")}
          </button>
        </div>
        <Link
          to="/"
          className="flex h-11 items-center justify-center text-sm font-medium text-muted-foreground hover:text-foreground"
        >
          {t("auth.guest")}
        </Link>
        <p className="mt-1 text-center text-[13px] text-muted-foreground">
          By continuing you agree to our{" "}
          <Link to="/terms" className="underline">
            Terms
          </Link>{" "}
          and{" "}
          <Link to="/privacy" className="underline">
            Privacy notice
          </Link>
          .
        </p>
      </div>
    </main>
  );
}
