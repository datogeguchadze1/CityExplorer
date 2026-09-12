import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import { badges } from "@/data/badges";
import { allQuests } from "@/data/quests";

export type ProgressState = {
  districtId: string;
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
  districtId: "vake",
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
  setDistrict: (id: string) => void;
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

  useEffect(() => {
    try {
      const raw = window.localStorage.getItem(STORAGE_KEY);
      if (raw) setState({ ...initial, ...(JSON.parse(raw) as ProgressState) });
    } catch {
      /* ignore */
    }
    setReady(true);
  }, []);

  useEffect(() => {
    if (!ready) return;
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
  }, [state, ready]);

  const setDistrict = useCallback((id: string) => {
    setState((s) => ({ ...s, districtId: id }));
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
      setDistrict,
      completeQuest,
      unlock,
      finishOnboarding,
      reset,
      badgeUnlocked: (requiredPoints: number) => state.points >= requiredPoints,
    }),
    [state, ready, setDistrict, completeQuest, unlock, finishOnboarding, reset],
  );

  return <ProgressContext.Provider value={value}>{children}</ProgressContext.Provider>;
}

export function useProgress() {
  const ctx = useContext(ProgressContext);
  if (!ctx) throw new Error("useProgress must be used inside ProgressProvider");
  return ctx;
}
