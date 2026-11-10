import { useQuery } from "@tanstack/react-query";
import { apiFetch, type LeaderboardInfo } from "@/lib/api";

export type LeaderboardEntry = {
  nickname: string;
  cityId: string;
  points: number;
  streak: number;
};

/** week: Monday to Sunday (Georgia). season: the running season. all: everything since joining. */
export type BoardScope = "week" | "season" | "all";

/**
 * Real players, best first (top 100) for one period. The API only exposes nickname, city, points and streak,
 * and only for players who chose a nickname and have at least one point in that period.
 */
export function useLeaderboard(scope: BoardScope) {
  return useQuery({
    queryKey: ["leaderboard", scope],
    staleTime: 15_000,
    retry: 1,
    queryFn: () => apiFetch<LeaderboardEntry[]>(`/api/leaderboard?scope=${scope}`),
  });
}

/** This week's dates and the running season (if any), to label the tabs. */
export function useLeaderboardInfo() {
  return useQuery({
    queryKey: ["leaderboard-info"],
    staleTime: 60_000,
    retry: 1,
    queryFn: () => apiFetch<LeaderboardInfo>("/api/leaderboard/info"),
  });
}
