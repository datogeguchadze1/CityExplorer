import { useCallback } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { ApiError, apiFetch, type MeResponse } from "@/lib/api";
import { useAuth } from "@/state/auth";

export const NICKNAME_PATTERN = /^[\p{L}\p{N}_ ]{3,20}$/u;

export type NicknameResult = "invalid" | "taken" | "error" | null;

/** The signed-in player's public nickname, and a function to change it. */
export function useNickname() {
  const { user } = useAuth();
  const userId = user?.id ?? null;
  const queryClient = useQueryClient();

  const query = useQuery({
    queryKey: ["my-nickname", userId],
    enabled: !!userId,
    queryFn: async (): Promise<string | null> => (await apiFetch<MeResponse>("/api/me")).nickname,
  });

  const save = useCallback(
    async (raw: string): Promise<NicknameResult> => {
      if (!userId) return "error";
      const name = raw.trim().replace(/\s+/g, " ");
      if (!NICKNAME_PATTERN.test(name)) return "invalid";
      try {
        await apiFetch("/api/me/nickname", { method: "PUT", json: { nickname: name } });
      } catch (e) {
        if (e instanceof ApiError) {
          if (e.status === 409) return "taken";
          if (e.status === 400) return "invalid";
        }
        return "error";
      }
      await queryClient.invalidateQueries({ queryKey: ["my-nickname", userId] });
      await queryClient.invalidateQueries({ queryKey: ["leaderboard"] });
      return null;
    },
    [userId, queryClient],
  );

  return { nickname: userId ? (query.data ?? null) : null, loading: query.isLoading, save };
}
