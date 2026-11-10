import { useQuery } from "@tanstack/react-query";
import { apiFetch, type TourDto, type TourSummary } from "@/lib/api";
import { useAuth } from "@/state/auth";

/** The free tours, in order. "Visited" counts come from the signed-in player's approved photos. */
export function useTours() {
  const { user } = useAuth();
  return useQuery({
    queryKey: ["tours", user?.id ?? null],
    staleTime: 60_000,
    retry: 1,
    queryFn: () => apiFetch<TourSummary[]>("/api/tours"),
  });
}

export function useTour(slug: string) {
  const { user } = useAuth();
  return useQuery({
    queryKey: ["tour", slug, user?.id ?? null],
    staleTime: 60_000,
    retry: 1,
    queryFn: () => apiFetch<TourDto>(`/api/tours/${encodeURIComponent(slug)}`),
  });
}
