import { useCallback } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { supabase } from "@/lib/supabase";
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
    queryFn: async (): Promise<string | null> => {
      const { data, error } = await supabase
        .from("profiles")
        .select("nickname")
        .eq("id", userId!)
        .maybeSingle();
      if (error) throw error;
      return (data?.nickname as string | null | undefined) ?? null;
    },
  });

  const save = useCallback(
    async (raw: string): Promise<NicknameResult> => {
      if (!userId) return "error";
      const name = raw.trim().replace(/\s+/g, " ");
      if (!NICKNAME_PATTERN.test(name)) return "invalid";
      const { error } = await supabase.from("profiles").upsert({ id: userId, nickname: name });
      if (error) return error.code === "23505" ? "taken" : "error";
      await queryClient.invalidateQueries({ queryKey: ["my-nickname", userId] });
      await queryClient.invalidateQueries({ queryKey: ["leaderboard"] });
      return null;
    },
    [userId, queryClient],
  );

  return { nickname: userId ? (query.data ?? null) : null, loading: query.isLoading, save };
}
