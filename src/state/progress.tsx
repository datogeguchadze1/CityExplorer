import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import { cities, DEFAULT_CITY_ID } from "@/data/cities";
import { apiFetch } from "@/lib/api";
import { useAuth } from "@/state/auth";
import { useMe } from "@/state/me";

/**
 * What the app remembers about itself: the chosen city and whether the welcome screen is done.
 * Points, streak, km and finished quests are NOT here: the server owns them (they come from GET /api/me)
 * and only change when a photo is approved.
 */
type Settings = { cityId: string; onboarded: boolean };

const STORAGE_KEY = "cq.settings.v1";
const initial: Settings = { cityId: DEFAULT_CITY_ID, onboarded: false };

type Ctx = Settings & {
  ready: boolean;
  /** From the server; 0 / [] while signed out or loading. */
  points: number;
  streak: number;
  km: number;
  completed: string[];
  setCity: (id: string) => void;
  finishOnboarding: () => void;
  badgeUnlocked: (requiredPoints: number) => boolean;
};

const ProgressContext = createContext<Ctx | null>(null);

export function ProgressProvider({ children }: { children: ReactNode }) {
  const [settings, setSettings] = useState<Settings>(initial);
  const [ready, setReady] = useState(false);
  const { user } = useAuth();
  const userId = user?.id ?? null;
  const me = useMe();
  // true once the signed-in user's settings were reconciled with the server (writes are blocked before that)
  const [syncedFor, setSyncedFor] = useState<string | null>(null);

  useEffect(() => {
    try {
      const raw = window.localStorage.getItem(STORAGE_KEY);
      if (raw) {
        const saved = JSON.parse(raw) as Partial<Settings>;
        const cityId = cities.some((c) => c.id === saved.cityId) ? saved.cityId! : DEFAULT_CITY_ID;
        setSettings({ cityId, onboarded: saved.onboarded === true });
      }
    } catch {
      /* ignore */
    }
    setReady(true);
  }, []);

  useEffect(() => {
    if (!ready) return;
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(settings));
  }, [settings, ready]);

  // Signed out: forget the previous player's settings.
  useEffect(() => {
    if (!ready || userId) return;
    setSyncedFor(null);
  }, [userId, ready]);

  // Signed in: use the server's settings, or (for a brand-new account) upload the ones chosen before signing up.
  useEffect(() => {
    if (!ready || !userId || !me.data || syncedFor === userId) return;
    if (me.data.onboarded) {
      setSettings({
        cityId: cities.some((c) => c.id === me.data.cityId) ? me.data.cityId : DEFAULT_CITY_ID,
        onboarded: true,
      });
    }
    setSyncedFor(userId);
  }, [ready, userId, me.data, syncedFor]);

  // Push changes to the API.
  useEffect(() => {
    if (!userId || syncedFor !== userId) return;
    const t = setTimeout(() => {
      void apiFetch("/api/me/settings", { method: "PUT", json: settings }).catch(() => {
        /* offline: the next change tries again */
      });
    }, 500);
    return () => clearTimeout(t);
  }, [settings, userId, syncedFor]);

  const setCity = useCallback((id: string) => setSettings((s) => ({ ...s, cityId: id })), []);
  const finishOnboarding = useCallback(() => setSettings((s) => ({ ...s, onboarded: true })), []);

  const points = userId ? (me.data?.points ?? 0) : 0;
  const value = useMemo<Ctx>(
    () => ({
      ...settings,
      ready,
      points,
      streak: userId ? (me.data?.streak ?? 0) : 0,
      km: userId ? Number(me.data?.km ?? 0) : 0,
      completed: userId ? (me.data?.completed ?? []) : [],
      setCity,
      finishOnboarding,
      badgeUnlocked: (requiredPoints: number) => points >= requiredPoints,
    }),
    [settings, ready, points, userId, me.data, setCity, finishOnboarding],
  );

  return <ProgressContext.Provider value={value}>{children}</ProgressContext.Provider>;
}

export function useProgress() {
  const ctx = useContext(ProgressContext);
  if (!ctx) throw new Error("useProgress must be used inside ProgressProvider");
  return ctx;
}
