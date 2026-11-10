import { useQuery } from "@tanstack/react-query";
import { apiFetch, type TodayQuestsResponse } from "@/lib/api";
import { questFromApi, type Quest } from "@/data/quests";
import { useAuth } from "@/state/auth";

/** Today's date in Georgia (UTC+4, no daylight saving), the same day the server uses. */
export function georgiaDay(now = Date.now()): string {
  return new Date(now + 4 * 3_600_000).toISOString().slice(0, 10);
}

/**
 * The signed-in player's three quests for today. The server picks them the first time they are asked for
 * (using the position sent along) and returns the same ones for the rest of the day, so the position is only
 * needed for that first call. Pass `ready = false` until the position is known so it is not chosen too early.
 */
export function useTodayQuests(center: [number, number], ready: boolean) {
  const { user } = useAuth();
  const day = georgiaDay();

  return useQuery({
    queryKey: ["quests-today", user?.id ?? null, day],
    enabled: !!user && ready,
    staleTime: 5 * 60_000,
    retry: 1,
    queryFn: async (): Promise<Quest[]> => {
      const [lng, lat] = center;
      const response = await apiFetch<TodayQuestsResponse>(
        `/api/quests/today?lat=${lat}&lng=${lng}`,
      );
      return response.quests.map(questFromApi);
    },
  });
}
