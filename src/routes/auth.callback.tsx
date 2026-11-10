import { useEffect, useRef } from "react";
import { createFileRoute, useNavigate } from "@tanstack/react-router";
import { Loader2 } from "lucide-react";
import { useAuth } from "@/state/auth";
import { useI18n } from "@/i18n";

export const Route = createFileRoute("/auth/callback")({
  head: () => ({ meta: [{ title: "Signing in: Lantern" }] }),
  component: AuthCallbackPage,
});

/** Google sends the player here as /auth/callback#token=...; we store the token and continue. */
function AuthCallbackPage() {
  const { t } = useI18n();
  const { completeExternalLogin } = useAuth();
  const navigate = useNavigate();
  const started = useRef(false);

  useEffect(() => {
    if (started.current) return; // React strict mode runs effects twice in development
    started.current = true;

    const token = new URLSearchParams(window.location.hash.slice(1)).get("token");
    // Remove the token from the address bar and history straight away.
    window.history.replaceState(null, "", window.location.pathname);

    if (!token) {
      void navigate({ to: "/login" });
      return;
    }
    void completeExternalLogin(token).then((error) => {
      void navigate({ to: error ? "/login" : "/" });
    });
  }, [completeExternalLogin, navigate]);

  return (
    <main
      role="status"
      className="grid min-h-screen place-items-center bg-background px-6 text-muted-foreground"
    >
      <p className="flex items-center gap-2 text-sm">
        <Loader2 className="size-4 animate-spin text-primary" aria-hidden /> {t("auth.signingIn")}
      </p>
    </main>
  );
}
