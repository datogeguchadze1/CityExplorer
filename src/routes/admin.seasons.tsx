import { createFileRoute, Link } from "@tanstack/react-router";
import { useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Pencil, Plus, Trash2 } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { apiFetch, type SeasonDto } from "@/lib/api";
import { useAuth } from "@/state/auth";
import { useIsAdmin } from "@/state/me";

export const Route = createFileRoute("/admin/seasons")({
  head: () => ({ meta: [{ title: "Seasons (admin): Lantern" }] }),
  component: AdminSeasonsPage,
});

const field =
  "h-11 w-full rounded-xl border border-border bg-card px-3 text-[15px] text-foreground placeholder:text-muted-foreground focus-visible:border-primary focus-visible:outline-none";
const label = "mb-1 block text-[13px] font-medium text-muted-foreground";

function AdminSeasonsPage() {
  const { user, loading: authLoading } = useAuth();
  const { isAdmin, loading } = useIsAdmin();

  return (
    <AppShell title="Seasons">
      {authLoading || loading ? (
        <p className="text-sm text-muted-foreground">Checking your access…</p>
      ) : !user ? (
        <p className="text-sm text-muted-foreground">
          <Link to="/login" className="font-semibold text-primary underline">
            Sign in
          </Link>{" "}
          with an admin account to manage seasons.
        </p>
      ) : !isAdmin ? (
        <p className="rounded-2xl border border-border bg-card p-5 text-sm text-muted-foreground">
          This account is not an admin.
        </p>
      ) : (
        <SeasonsManager />
      )}
    </AppShell>
  );
}

function SeasonsManager() {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState<string | null>(null);
  const [name, setName] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [prize, setPrize] = useState("");
  const [error, setError] = useState<string | null>(null);

  const seasons = useQuery({
    queryKey: ["admin-seasons"],
    queryFn: () => apiFetch<SeasonDto[]>("/api/admin/seasons"),
  });
  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ["admin-seasons"] });
    void queryClient.invalidateQueries({ queryKey: ["leaderboard-info"] });
    void queryClient.invalidateQueries({ queryKey: ["leaderboard"] });
  };

  function reset() {
    setEditing(null);
    setName("");
    setFrom("");
    setTo("");
    setPrize("");
    setError(null);
  }

  const save = useMutation({
    mutationFn: () =>
      apiFetch<SeasonDto>(editing ? `/api/admin/seasons/${editing}` : "/api/admin/seasons", {
        method: editing ? "PUT" : "POST",
        json: { name, startsOn: from, endsOn: to, prize: prize.trim() || null },
      }),
    onSuccess: () => {
      reset();
      refresh();
    },
    onError: (e) => setError(e instanceof Error ? e.message : "Could not save the season."),
  });

  const remove = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/admin/seasons/${id}`, { method: "DELETE" }),
    onSuccess: () => {
      reset();
      refresh();
    },
  });

  function edit(s: SeasonDto) {
    setEditing(s.id);
    setName(s.name);
    setFrom(s.startsOn);
    setTo(s.endsOn);
    setPrize(s.prize ?? "");
    setError(null);
  }

  function submit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    save.mutate();
  }

  const rows = seasons.data ?? [];
  const today = new Date().toISOString().slice(0, 10);

  return (
    <div className="space-y-6">
      <form onSubmit={submit} className="rounded-2xl border border-border bg-card p-4">
        <h2 className="font-display text-lg font-semibold">
          {editing ? "Edit season" : "New season"}
        </h2>
        <div className="mt-3 grid grid-cols-2 gap-3">
          <div className="col-span-2">
            <label htmlFor="s-name" className={label}>
              Name
            </label>
            <input
              id="s-name"
              value={name}
              maxLength={60}
              onChange={(e) => setName(e.target.value)}
              required
              className={field}
            />
          </div>
          <div>
            <label htmlFor="s-from" className={label}>
              First day
            </label>
            <input
              id="s-from"
              type="date"
              value={from}
              onChange={(e) => setFrom(e.target.value)}
              required
              className={field}
            />
          </div>
          <div>
            <label htmlFor="s-to" className={label}>
              Last day (included)
            </label>
            <input
              id="s-to"
              type="date"
              value={to}
              onChange={(e) => setTo(e.target.value)}
              required
              className={field}
            />
          </div>
          <div className="col-span-2">
            <label htmlFor="s-prize" className={label}>
              Prize text (optional: only write what you will really give)
            </label>
            <input
              id="s-prize"
              value={prize}
              maxLength={200}
              onChange={(e) => setPrize(e.target.value)}
              className={field}
            />
          </div>
        </div>
        {error && (
          <p role="alert" className="mt-3 text-sm text-destructive">
            {error}
          </p>
        )}
        <div className="mt-4 flex gap-2">
          <button
            type="submit"
            disabled={save.isPending}
            className="inline-flex h-11 items-center gap-2 rounded-xl bg-primary px-4 text-[15px] font-semibold text-primary-foreground disabled:opacity-60"
          >
            <Plus className="size-4" aria-hidden /> {editing ? "Save" : "Create"}
          </button>
          {editing && (
            <button
              type="button"
              onClick={reset}
              className="h-11 rounded-xl border border-border px-4 text-[15px] font-medium"
            >
              Cancel
            </button>
          )}
        </div>
      </form>

      <section aria-label="Seasons">
        <h2 className="font-display text-lg font-semibold">
          {rows.length} season{rows.length === 1 ? "" : "s"}
        </h2>
        {seasons.isLoading ? (
          <p className="mt-3 text-sm text-muted-foreground">Loading…</p>
        ) : rows.length === 0 ? (
          <p className="mt-3 text-sm text-muted-foreground">
            No seasons yet. Until one is running, the ranking only shows this week and all time.
          </p>
        ) : (
          <ul className="mt-3 divide-y divide-border rounded-2xl border border-border bg-card">
            {rows.map((s) => {
              const state =
                s.endsOn < today ? "Ended" : s.startsOn > today ? "Upcoming" : "Running";
              return (
                <li key={s.id} className="flex items-center gap-3 px-3.5 py-3">
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-[15px] font-semibold">{s.name}</p>
                    <p className="truncate text-[13px] text-muted-foreground">
                      <span className={state === "Running" ? "font-medium text-easy" : ""}>
                        {state}
                      </span>{" "}
                      · {s.startsOn} → {s.endsOn}
                      {s.prize ? ` · ${s.prize}` : ""}
                    </p>
                  </div>
                  <button
                    type="button"
                    onClick={() => edit(s)}
                    aria-label={`Edit ${s.name}`}
                    className="grid size-10 place-items-center rounded-xl border border-border hover:bg-secondary"
                  >
                    <Pencil className="size-4" aria-hidden />
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      if (window.confirm(`Delete the season "${s.name}"?`)) remove.mutate(s.id);
                    }}
                    aria-label={`Delete ${s.name}`}
                    className="grid size-10 place-items-center rounded-xl border border-border hover:bg-secondary"
                  >
                    <Trash2 className="size-4" aria-hidden />
                  </button>
                </li>
              );
            })}
          </ul>
        )}
      </section>
    </div>
  );
}
