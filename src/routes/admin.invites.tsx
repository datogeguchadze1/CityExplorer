import { createFileRoute, Link } from "@tanstack/react-router";
import { useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Copy, Plus, Power } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { apiFetch, type InviteDto } from "@/lib/api";
import { cn } from "@/lib/utils";
import { useAuth } from "@/state/auth";
import { useIsAdmin } from "@/state/me";

export const Route = createFileRoute("/admin/invites")({
  head: () => ({ meta: [{ title: "Invites (admin): Lantern" }] }),
  component: AdminInvitesPage,
});

const field =
  "h-11 w-full rounded-xl border border-border bg-card px-3 text-[15px] text-foreground placeholder:text-muted-foreground focus-visible:border-primary focus-visible:outline-none";
const label = "mb-1 block text-[13px] font-medium text-muted-foreground";

function AdminInvitesPage() {
  const { user, loading: authLoading } = useAuth();
  const { isAdmin, loading } = useIsAdmin();

  return (
    <AppShell title="Invites">
      {authLoading || loading ? (
        <p className="text-sm text-muted-foreground">Checking your access…</p>
      ) : !user ? (
        <p className="text-sm text-muted-foreground">
          <Link to="/login" className="font-semibold text-primary underline">
            Sign in
          </Link>{" "}
          with an admin account to manage invites.
        </p>
      ) : !isAdmin ? (
        <p className="rounded-2xl border border-border bg-card p-5 text-sm text-muted-foreground">
          This account is not an admin.
        </p>
      ) : (
        <InvitesManager />
      )}
    </AppShell>
  );
}

function statusOf(c: InviteDto): { text: string; tone: string } {
  if (!c.isActive) return { text: "Switched off", tone: "text-muted-foreground" };
  if (c.expiresAt && new Date(c.expiresAt).getTime() < Date.now())
    return { text: "Expired", tone: "text-muted-foreground" };
  if (c.usedCount >= c.maxUses) return { text: "Used", tone: "text-muted-foreground" };
  return { text: "Open", tone: "text-easy" };
}

function InvitesManager() {
  const queryClient = useQueryClient();
  const [count, setCount] = useState("5");
  const [maxUses, setMaxUses] = useState("1");
  const [note, setNote] = useState("");
  const [days, setDays] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [copied, setCopied] = useState<string | null>(null);

  const invites = useQuery({
    queryKey: ["admin-invites"],
    queryFn: () => apiFetch<InviteDto[]>("/api/admin/invites"),
  });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ["admin-invites"] });

  const create = useMutation({
    mutationFn: () =>
      apiFetch<InviteDto[]>("/api/admin/invites", {
        method: "POST",
        json: {
          count: Number(count),
          maxUses: Number(maxUses),
          note: note.trim() || null,
          expiresInDays: days ? Number(days) : null,
        },
      }),
    onSuccess: () => {
      setError(null);
      void refresh();
    },
    onError: (e) => setError(e instanceof Error ? e.message : "Could not create codes."),
  });

  const switchOff = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/admin/invites/${id}`, { method: "DELETE" }),
    onSuccess: () => void refresh(),
  });

  async function copy(code: string) {
    await navigator.clipboard.writeText(code).catch(() => undefined);
    setCopied(code);
    setTimeout(() => setCopied((c) => (c === code ? null : c)), 1500);
  }

  function submit(e: FormEvent) {
    e.preventDefault();
    create.mutate();
  }

  const rows = invites.data ?? [];

  return (
    <div className="space-y-6">
      <form onSubmit={submit} className="rounded-2xl border border-border bg-card p-4">
        <h2 className="font-display text-lg font-semibold">Create invite codes</h2>
        <div className="mt-3 grid grid-cols-2 gap-3">
          <div>
            <label htmlFor="inv-count" className={label}>
              How many codes
            </label>
            <input
              id="inv-count"
              type="number"
              min={1}
              max={50}
              value={count}
              onChange={(e) => setCount(e.target.value)}
              className={field}
            />
          </div>
          <div>
            <label htmlFor="inv-uses" className={label}>
              Uses per code
            </label>
            <input
              id="inv-uses"
              type="number"
              min={1}
              max={1000}
              value={maxUses}
              onChange={(e) => setMaxUses(e.target.value)}
              className={field}
            />
          </div>
          <div>
            <label htmlFor="inv-note" className={label}>
              Note (who it is for)
            </label>
            <input
              id="inv-note"
              value={note}
              maxLength={200}
              onChange={(e) => setNote(e.target.value)}
              className={field}
            />
          </div>
          <div>
            <label htmlFor="inv-days" className={label}>
              Expires after (days, optional)
            </label>
            <input
              id="inv-days"
              type="number"
              min={1}
              max={365}
              value={days}
              onChange={(e) => setDays(e.target.value)}
              className={field}
            />
          </div>
        </div>
        {error && (
          <p role="alert" className="mt-3 text-sm text-destructive">
            {error}
          </p>
        )}
        <button
          type="submit"
          disabled={create.isPending}
          className="mt-4 inline-flex h-11 items-center gap-2 rounded-xl bg-primary px-4 text-[15px] font-semibold text-primary-foreground disabled:opacity-60"
        >
          <Plus className="size-4" aria-hidden /> Create
        </button>
      </form>

      <section aria-label="Invite codes">
        <h2 className="font-display text-lg font-semibold">
          {rows.length} code{rows.length === 1 ? "" : "s"}
        </h2>
        {invites.isLoading ? (
          <p className="mt-3 text-sm text-muted-foreground">Loading…</p>
        ) : rows.length === 0 ? (
          <p className="mt-3 text-sm text-muted-foreground">No codes yet.</p>
        ) : (
          <ul className="mt-3 divide-y divide-border rounded-2xl border border-border bg-card">
            {rows.map((c) => {
              const status = statusOf(c);
              return (
                <li key={c.id} className="flex items-center gap-3 px-3.5 py-3">
                  <div className="min-w-0 flex-1">
                    <p className="font-mono text-[17px] font-semibold tracking-wider">{c.code}</p>
                    <p className="truncate text-[13px] text-muted-foreground">
                      <span className={cn("font-medium", status.tone)}>{status.text}</span> ·{" "}
                      {c.usedCount}/{c.maxUses} used
                      {c.note ? ` · ${c.note}` : ""}
                    </p>
                  </div>
                  <button
                    type="button"
                    onClick={() => void copy(c.code)}
                    aria-label={`Copy ${c.code}`}
                    className="grid size-10 place-items-center rounded-xl border border-border hover:bg-secondary"
                  >
                    {copied === c.code ? (
                      <span className="text-xs font-semibold text-easy">Copied</span>
                    ) : (
                      <Copy className="size-4" aria-hidden />
                    )}
                  </button>
                  {c.isActive && (
                    <button
                      type="button"
                      onClick={() => switchOff.mutate(c.id)}
                      aria-label={`Switch off ${c.code}`}
                      className="grid size-10 place-items-center rounded-xl border border-border hover:bg-secondary"
                    >
                      <Power className="size-4" aria-hidden />
                    </button>
                  )}
                </li>
              );
            })}
          </ul>
        )}
      </section>
    </div>
  );
}
