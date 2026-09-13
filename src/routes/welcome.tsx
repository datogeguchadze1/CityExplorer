import { createFileRoute, useNavigate } from "@tanstack/react-router";
import { useState } from "react";
import { Camera, Map, Trophy } from "lucide-react";
import { Button } from "@/components/ui/button";
import { districts } from "@/data/districts";
import { useI18n } from "@/i18n";
import { useProgress } from "@/state/progress";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/welcome")({
  head: () => ({
    meta: [
      { title: "დაწყება — Quest Tbilisi" },
      {
        name: "description",
        content: "როგორ მუშაობს Quest Tbilisi: ყოველდღიური დავალებები, ფოტო-დადასტურება, ლიდერბორდი.",
      },
      { property: "og:title", content: "დაწყება — Quest Tbilisi" },
      { property: "og:description", content: "სამი ნაბიჯი და ქალაქი თამაშად იქცევა." },
    ],
  }),
  component: WelcomePage,
});

function WelcomePage() {
  const { t, loc } = useI18n();
  const { setDistrict, districtId, finishOnboarding } = useProgress();
  const navigate = useNavigate();
  const [step, setStep] = useState(0);

  const slides = [
    { icon: Map, title: t("welcome.s1t"), body: t("welcome.s1d") },
    { icon: Camera, title: t("welcome.s2t"), body: t("welcome.s2d") },
    { icon: Trophy, title: t("welcome.s3t"), body: t("welcome.s3d") },
  ];

  const start = () => {
    finishOnboarding();
    navigate({ to: "/" });
  };

  const last = step === slides.length;
  const slide = slides[Math.min(step, slides.length - 1)]!;

  return (
    <div className="flex min-h-screen flex-col bg-[image:var(--gradient-night)] px-6 py-10">
      <div className="mx-auto flex w-full max-w-md flex-1 flex-col">
        <div className="flex items-center justify-between">
          <span className="font-display font-bold">{t("app.name")}</span>
          <button onClick={start} className="text-sm text-muted-foreground">
            {t("welcome.skip")}
          </button>
        </div>

        <div className="flex flex-1 flex-col justify-center">
          {!last ? (
            <div key={step} className="animate-pop text-center">
              <div className="animate-float mx-auto grid size-24 place-items-center rounded-[2rem] bg-[image:var(--gradient-primary)] shadow-[var(--shadow-glow)]">
                <slide.icon className="size-11 text-primary-foreground" />
              </div>
              <h1 className="mt-8 font-display text-3xl font-extrabold leading-tight">
                {slide.title}
              </h1>
              <p className="mt-3 text-base leading-relaxed text-muted-foreground">{slide.body}</p>
            </div>
          ) : (
            <div className="animate-pop">
              <h1 className="text-center font-display text-2xl font-extrabold">
                {t("welcome.pick")}
              </h1>
              <div className="mt-6 grid grid-cols-2 gap-3">
                {districts.map((d) => (
                  <button
                    key={d.id}
                    onClick={() => setDistrict(d.id)}
                    className={cn(
                      "surface-card rounded-2xl px-4 py-4 text-sm font-semibold transition",
                      districtId === d.id && "border-primary/60 text-primary",
                    )}
                  >
                    {loc(d.name)}
                  </button>
                ))}
              </div>
            </div>
          )}
        </div>

        <div className="space-y-4">
          <div className="flex justify-center gap-2">
            {[0, 1, 2, 3].map((i) => (
              <span
                key={i}
                className={cn(
                  "h-1.5 rounded-full transition-all",
                  i === step ? "w-6 bg-primary" : "w-1.5 bg-muted",
                )}
              />
            ))}
          </div>
          <Button
            className="h-13 w-full rounded-2xl bg-[image:var(--gradient-primary)] py-4 text-base font-bold text-primary-foreground shadow-[var(--shadow-glow)] hover:opacity-90"
            onClick={() => (last ? start() : setStep((s) => s + 1))}
          >
            {last ? t("welcome.start") : t("welcome.next")}
          </Button>
        </div>
      </div>
    </div>
  );
}
