import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from "react";
import { badges } from "@/data/badges";
import { allQuests } from "@/data/quests";
import { cities, DEFAULT_CITY_ID } from "@/data/cities";
import { supabase } from "@/lib/supabase";
import { useAuth } from "@/state/auth";

export type ProgressState = {
  cityId: string; // stored in the profiles.district_id column
  completed: string[];
  points: number;
  streak: number;
  km: number;
  days: number[]; // days of current month completed
  onboarded: boolean;
  unlocked: string[]; // tour pack ids / "catalogue"
};

const STORAGE_KEY = "cq.progress.v1";

const initial: ProgressState = {
  cityId: DEFAULT_CITY_ID,
  completed: [],
  points: 0,
  streak: 3,
  km: 0,
  days: [],
  onboarded: false,
  unlocked: [],
};

type Ctx = ProgressState & {
  ready: boolean;
  setCity: (id: string) => void;
  completeQuest: (questId: string) => { points: number; newBadge?: string | undefined };
  unlock: (id: string) => void;
  finishOnboarding: () => void;
  reset: () => void;
  badgeUnlocked: (requiredPoints: number) => boolean;
};

const ProgressContext = createContext<Ctx | null>(null);

export function ProgressProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<ProgressState>(initial);
  const [ready, setReady] = useState(false);
  const { user } = useAuth();
  const userId = user?.id ?? null;
  // true once the signed-in user's server data has been loaded (writes are blocked before that)
  const [syncedFor, setSyncedFor] = useState<string | null>(null);
  const savedCompletions = useRef<Set<string>>(new Set());
  const prevUserId = useRef<string | null>(null);

  useEffect(() => {
    try {
      const raw = window.localStorage.getItem(STORAGE_KEY);
      if (raw) {
        const saved = JSON.parse(raw) as Partial<ProgressState> & { districtId?: string };
        delete saved.districtId; // older saves stored a district; the app now asks for a city
        const cityId = cities.some((c) => c.id === saved.cityId) ? saved.cityId! : DEFAULT_CITY_ID;
        setState({ ...initial, ...saved, cityId });
      }
    } catch {
      /* ignore */
    }
    setReady(true);
  }, []);

  useEffect(() => {
    if (!ready) return;
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
  }, [state, ready]);

  // Load (or first-time upload) progress when a user signs in; clear it on sign-out.
  useEffect(() => {
    if (!ready) return;
    if (!userId) {
      if (prevUserId.current) setState(initial);
      prevUserId.current = null;
      savedCompletions.current = new Set();
      setSyncedFor(null);
      return;
    }
    prevUserId.current = userId;
    let cancelled = false;
    (async () => {
      const [{ data: profile }, { data: rows }] = await Promise.all([
        supabase.from("profiles").select("*").eq("id", userId).maybeSingle(),
        supabase.from("completions").select("quest_id").eq("user_id", userId),
      ]);
      if (cancelled) return;
      const serverCompleted = (rows ?? []).map((r) => r.quest_id as string);
      const hasServerData = !!profile && (profile.onboarded || serverCompleted.length > 0);
      if (hasServerData) {
        savedCompletions.current = new Set(serverCompleted);
        setState({
          cityId: cities.some((c) => c.id === profile.district_id)
            ? profile.district_id
            : DEFAULT_CITY_ID,
          completed: serverCompleted,
          points: profile.points,
          streak: profile.streak,
          km: Number(profile.km),
          days: profile.days ?? [],
          onboarded: profile.onboarded,
          unlocked: profile.unlocked ?? [],
        });
      }
      // otherwise: new account -> local progress (if any) is uploaded by the effects below
      setSyncedFor(userId);
    })().catch(() => {
      /* offline: keep working from local state */
    });
    return () => {
      cancelled = true;
    };
  }, [userId, ready]);

  // Push profile changes to Supabase.
  useEffect(() => {
    if (!userId || syncedFor !== userId) return;
    const t = setTimeout(() => {
      void supabase.from("profiles").upsert({
        id: userId,
        district_id: state.cityId,
        points: state.points,
        streak: state.streak,
        km: state.km,
        days: state.days,
        unlocked: state.unlocked,
        onboarded: state.onboarded,
      });
    }, 500);
    return () => clearTimeout(t);
  }, [state, userId, syncedFor]);

  // Record newly completed quests.
  useEffect(() => {
    if (!userId || syncedFor !== userId) return;
    const fresh = state.completed.filter((id) => !savedCompletions.current.has(id));
    if (fresh.length === 0) return;
    fresh.forEach((id) => savedCompletions.current.add(id));
    void supabase.from("completions").upsert(
      fresh.map((id) => ({
        user_id: userId,
        quest_id: id,
        points: allQuests.find((q) => q.id === id)?.points ?? 1,
      })),
      { onConflict: "user_id,quest_id", ignoreDuplicates: true },
    );
  }, [state.completed, userId, syncedFor]);

  const setCity = useCallback((id: string) => {
    setState((s) => ({ ...s, cityId: id }));
  }, []);

  const unlock = useCallback((id: string) => {
    setState((s) => (s.unlocked.includes(id) ? s : { ...s, unlocked: [...s.unlocked, id] }));
  }, []);

  const finishOnboarding = useCallback(() => {
    setState((s) => ({ ...s, onboarded: true }));
  }, []);

  const reset = useCallback(() => setState(initial), []);

  const completeQuest = useCallback((questId: string) => {
    const quest = allQuests.find((q) => q.id === questId);
    const gained = quest?.points ?? 1;
    let newBadge: string | undefined;
    setState((s) => {
      if (s.completed.includes(questId)) return s;
      const points = s.points + gained;
      const before = badges.filter((b) => b.requiredPoints <= s.points).length;
      const after = badges.filter((b) => b.requiredPoints <= points).length;
      if (after > before) newBadge = badges[after - 1]!.id;
      const today = new Date().getDate();
      return {
        ...s,
        completed: [...s.completed, questId],
        points,
        km: Math.round((s.km + (quest?.distanceKm ?? 1)) * 10) / 10,
        streak: s.days.includes(today) ? s.streak : s.streak + 1,
        days: s.days.includes(today) ? s.days : [...s.days, today],
      };
    });
    return { points: gained, newBadge };
  }, []);

  const value = useMemo<Ctx>(
    () => ({
      ...state,
      ready,
      setCity,
      completeQuest,
      unlock,
      finishOnboarding,
      reset,
      badgeUnlocked: (requiredPoints: number) => state.points >= requiredPoints,
    }),
    [state, ready, setCity, completeQuest, unlock, finishOnboarding, reset],
  );

  return <ProgressContext.Provider value={value}>{children}</ProgressContext.Provider>;
}

export function useProgress() {
  const ctx = useContext(ProgressContext);
  if (!ctx) throw new Error("useProgress must be used inside ProgressProvider");
  return ctx;
}
