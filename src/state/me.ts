import { useQuery } from "@tanstack/react-query";
import { apiFetch, type MeResponse } from "@/lib/api";
import { useAuth } from "@/state/auth";

/** The signed-in player's account data from the server. */
export function useMe() {
  const { user } = useAuth();
  return useQuery({
    queryKey: ["me", user?.id ?? null],
    enabled: !!user,
    queryFn: () => apiFetch<MeResponse>("/api/me"),
  });
}

export function useIsAdmin() {
  const me = useMe();
  return { isAdmin: me.data?.isAdmin === true, loading: me.isLoading };
}
