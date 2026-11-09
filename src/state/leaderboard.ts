import { useQuery } from "@tanstack/react-query";
import { supabase } from "@/lib/supabase";

export type LeaderboardEntry = {
  nickname: string;
  city_id: string;
  points: number;
  streak: number;
};

/**
 * Real players, best first. Reads the public `leaderboard` view, which only exposes
 * nickname, city, points and streak for players who chose a nickname and have points.
 */
export function useLeaderboard() {
  return useQuery({
    queryKey: ["leaderboard"],
    staleTime: 15_000,
    retry: 1,
    queryFn: async (): Promise<LeaderboardEntry[]> => {
      const { data, error } = await supabase
        .from("leaderboard")
        .select("nickname, city_id, points, streak")
        .order("points", { ascending: false })
        .order("nickname", { ascending: true })
        .limit(100);
      if (error) throw error;
      return (data ?? []) as LeaderboardEntry[];
    },
  });
}
