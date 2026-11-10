import { useEffect, useRef, useState } from "react";
import { createFileRoute, Link, useNavigate } from "@tanstack/react-router";
import { Loader2 } from "lucide-react";
import { useAuth } from "@/state/auth";
import { useI18n } from "@/i18n";

export const Route = createFileRoute("/auth/confirm")({
  head: () => ({ meta: [{ title: "Confirm your email: Lantern" }] }),
  component: ConfirmEmailPage,
});

/** The link in the confirmation email opens /auth/confirm?email=...&token=...; confirming also signs the player in. */
function ConfirmEmailPage() {
  const { t } = useI18n();
  const { confirmEmail } = useAuth();
  const navigate = useNavigate();
  const started = useRef(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (started.current) return; // React strict mode runs effects twice in development
    started.current = true;

    const params = new URLSearchParams(window.location.search);
    const email = params.get("email");
    const token = params.get("token");
    window.history.replaceState(null, "", window.location.pathname); // keep the token out of the address bar

    if (!email || !token) {
      setError(t("auth.linkBad"));
      return;
    }
    void confirmEmail(email, token).then((err) => {
      if (err) setError(err);
      else void navigate({ to: "/" });
    });
  }, [confirmEmail, navigate, t]);

  return (
    <main className="grid min-h-screen place-items-center bg-background px-6 text-center">
      {error ? (
        <div className="max-w-sm">
          <p role="alert" className="text-sm text-destructive">
            {error}
          </p>
          <Link
            to="/login"
            className="mt-4 inline-flex min-h-11 items-center font-semibold text-primary underline"
          >
            {t("auth.backToSignIn")}
          </Link>
        </div>
      ) : (
        <p role="status" className="flex items-center gap-2 text-sm text-muted-foreground">
          <Loader2 className="size-4 animate-spin text-primary" aria-hidden />{" "}
          {t("auth.confirming")}
        </p>
      )}
    </main>
  );
}
