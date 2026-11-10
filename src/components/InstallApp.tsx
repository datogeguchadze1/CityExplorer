import { useEffect, useState } from "react";
import { Download, Share } from "lucide-react";
import { useI18n } from "@/i18n";

/** The browser's "install this app" offer (Chrome and Edge on Android and desktop). Not in the standard TypeScript types. */
type InstallPrompt = Event & {
  prompt: () => Promise<void>;
  userChoice: Promise<{ outcome: "accepted" | "dismissed" }>;
};

declare global {
  interface Window {
    /** The install offer, kept by the small script in the page head (see __root.tsx). */
    __installPrompt?: InstallPrompt | null;
  }
}

function isStandalone() {
  return (
    window.matchMedia("(display-mode: standalone)").matches ||
    (navigator as Navigator & { standalone?: boolean }).standalone === true
  );
}

/**
 * "Get the app": one tap on Android and desktop Chrome/Edge; step-by-step on iPhone (Safari has no install button);
 * and a hint for other browsers. Hidden once the app is already installed.
 */
export function InstallApp() {
  const { t } = useI18n();
  const [prompt, setPrompt] = useState<InstallPrompt | null>(null);
  const [installed, setInstalled] = useState(false);
  const [ios, setIos] = useState(false);

  useEffect(() => {
    setInstalled(isStandalone());
    const ua = navigator.userAgent;
    // iPads report as Macs now; touch support tells them apart.
    setIos(/iPhone|iPad|iPod/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1));

    // The offer may already have arrived (it comes once, early), and may change later (after installing).
    const sync = () => {
      setPrompt(window.__installPrompt ?? null);
      if (!window.__installPrompt && isStandalone()) setInstalled(true);
    };
    sync();
    window.addEventListener("lantern-install", sync);
    return () => window.removeEventListener("lantern-install", sync);
  }, []);

  if (installed) return null;

  return (
    <section aria-label={t("app.get")} className="mt-5">
      <h2 className="mb-2 font-display text-lg font-semibold">{t("app.get")}</h2>
      <div className="rounded-2xl border border-border bg-card p-4">
        <p className="text-sm leading-relaxed text-muted-foreground">{t("app.getBody")}</p>
        {prompt ? (
          <button
            type="button"
            onClick={() => {
              void prompt.prompt();
              // The offer can be used once; after the choice it is gone either way.
              void prompt.userChoice.then(() => {
                window.__installPrompt = null;
                setPrompt(null);
              });
            }}
            className="mt-3 inline-flex h-11 items-center gap-2 rounded-xl bg-primary px-4 text-[15px] font-semibold text-primary-foreground"
          >
            <Download className="size-4" aria-hidden /> {t("app.install")}
          </button>
        ) : ios ? (
          <p className="mt-3 flex items-start gap-2 text-sm leading-relaxed">
            <Share className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden />
            <span>{t("app.iosSteps")}</span>
          </p>
        ) : (
          <p className="mt-3 text-sm leading-relaxed">{t("app.otherSteps")}</p>
        )}
      </div>
    </section>
  );
}
