import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import { hammingDistance } from "@/lib/image";

export type SubmissionStatus = "pending" | "approved" | "review" | "rejected" | "error";

export type Submission = {
  id: string;
  questId: string;
  questTitle: string;
  status: SubmissionStatus;
  createdAt: number;
  hash: string;
  thumb: string;
  hasSelfie: boolean;
  hasLocation: boolean;
  confidence?: number;
  summary?: string;
  reasons?: string[];
  flags?: string[];
};

const STORAGE_KEY = "cq.submissions.v1";

type Ctx = {
  submissions: Submission[];
  add: (s: Submission) => void;
  update: (id: string, patch: Partial<Submission>) => void;
  findDuplicate: (hash: string, questId: string) => Submission | undefined;
  clear: () => void;
};

const SubmissionsContext = createContext<Ctx | null>(null);

export function SubmissionsProvider({ children }: { children: ReactNode }) {
  const [submissions, setSubmissions] = useState<Submission[]>([]);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    try {
      const raw = window.localStorage.getItem(STORAGE_KEY);
      if (raw) setSubmissions(JSON.parse(raw) as Submission[]);
    } catch {
      /* ignore */
    }
    setReady(true);
  }, []);

  useEffect(() => {
    if (!ready) return;
    try {
      window.localStorage.setItem(STORAGE_KEY, JSON.stringify(submissions.slice(0, 40)));
    } catch {
      /* quota */
    }
  }, [submissions, ready]);

  const add = useCallback((s: Submission) => setSubmissions((list) => [s, ...list]), []);

  const update = useCallback(
    (id: string, patch: Partial<Submission>) =>
      setSubmissions((list) => list.map((s) => (s.id === id ? { ...s, ...patch } : s))),
    [],
  );

  const findDuplicate = useCallback(
    (hash: string, questId: string) =>
      submissions.find((s) => s.questId !== questId && hammingDistance(s.hash, hash) <= 6),
    [submissions],
  );

  const clear = useCallback(() => setSubmissions([]), []);

  const value = useMemo<Ctx>(
    () => ({ submissions, add, update, findDuplicate, clear }),
    [submissions, add, update, findDuplicate, clear],
  );

  return <SubmissionsContext.Provider value={value}>{children}</SubmissionsContext.Provider>;
}

export function useSubmissions() {
  const ctx = useContext(SubmissionsContext);
  if (!ctx) throw new Error("useSubmissions must be used inside SubmissionsProvider");
  return ctx;
}
