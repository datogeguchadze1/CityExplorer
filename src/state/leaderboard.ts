import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "@/lib/api";

export type LeaderboardEntry = {
  nickname: string;
  cityId: string;
  points: number;
  streak: number;
};

/**
 * Real players, best first (top 100). The API only exposes nickname, city, points and streak,
 * and only for players who chose a nickname and have at least one point.
 */
export function useLeaderboard() {
  return useQuery({
    queryKey: ["leaderboard"],
    staleTime: 15_000,
    retry: 1,
    queryFn: () => apiFetch<LeaderboardEntry[]>("/api/leaderboard"),
  });
}
