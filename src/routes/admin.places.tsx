import { createFileRoute, Link } from "@tanstack/react-router";
import { lazy, useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Download, MapPin, Pencil, Plus, Power } from "lucide-react";
import { AppShell } from "@/components/AppShell";
import { ClientOnly } from "@/components/ClientOnly";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { cities, getCity } from "@/data/cities";
import {
  apiFetch,
  type AdminPlace,
  type AdminPlacesResponse,
  type ContentSeedResult,
  type OsmImportResult,
  type PlaceUpsert,
} from "@/lib/api";
import { cn } from "@/lib/utils";
import { useAuth } from "@/state/auth";
import { useIsAdmin } from "@/state/me";

const PlacePicker = lazy(() => import("@/components/PlacePicker"));

export const Route = createFileRoute("/admin/places")({
  head: () => ({ meta: [{ title: "Places (admin): Lantern" }] }),
  component: AdminPlacesPage,
});

const CATEGORIES = [
  "landmark",
  "viewpoint",
  "art",
  "culture",
  "history",
  "nature",
  "food",
  "architecture",
  "other",
];

const field =
  "h-11 w-full rounded-xl border border-border bg-card px-3 text-[15px] text-foreground placeholder:text-muted-foreground focus-visible:border-primary focus-visible:outline-none";
const area = cn(field, "h-20 py-2");
const label = "mb-1 block text-[13px] font-medium text-muted-foreground";

type Draft = {
  cityId: string;
  titleEn: string;
  titleKa: string;
  descriptionEn: string;
  descriptionKa: string;
  hintEn: string;
  hintKa: string;
  category: string;
  radiusMeters: string;
  lat: number | null;
  lng: number | null;
  isActive: boolean;
};

const emptyDraft = (cityId: string): Draft => ({
  cityId,
  titleEn: "",
  titleKa: "",
  descriptionEn: "",
  descriptionKa: "",
  hintEn: "",
  hintKa: "",
  category: "landmark",
  radiusMeters: "100",
  lat: null,
  lng: null,
  isActive: true,
});

const draftFrom = (p: AdminPlace): Draft => ({
  cityId: p.cityId,
  titleEn: p.titleEn,
  titleKa: p.titleKa,
  descriptionEn: p.descriptionEn,
  descriptionKa: p.descriptionKa,
  hintEn: p.hintEn,
  hintKa: p.hintKa,
  category: p.category,
  radiusMeters: String(p.radiusMeters),
  lat: p.lat,
  lng: p.lng,
  isActive: p.isActive,
});

function AdminPlacesPage() {
  const { user, loading: authLoading } = useAuth();
  const { isAdmin, loading } = useIsAdmin();

  return (
    <AppShell title="Places">
      {authLoading || loading ? (
        <p className="text-sm text-muted-foreground">Checking your access…</p>
      ) : !user ? (
        <p className="text-sm text-muted-foreground">
          <Link to="/login" className="font-semibold text-primary underline">
            Sign in
          </Link>{" "}
          with an admin account to manage places.
        </p>
      ) : !isAdmin ? (
        <p className="rounded-2xl border border-border bg-card p-5 text-sm text-muted-foreground">
          This account is not an admin. Ask the owner to add your email as the admin account.
        </p>
      ) : (
        <PlacesManager />
      )}
    </AppShell>
  );
}

function PlacesManager() {
  const queryClient = useQueryClient();
  const [city, setCity] = useState("");
  const [source, setSource] = useState("");
  const [active, setActive] = useState("true");
  const [q, setQ] = useState("");
  const [editing, setEditing] = useState<AdminPlace | "new" | null>(null);
  const [importCity, setImportCity] = useState("tbilisi");
  const [importMessage, setImportMessage] = useState<string | null>(null);

  const params = new URLSearchParams({ take: "100" });
  if (city) params.set("city", city);
  if (source) params.set("source", source);
  if (active) params.set("active", active);
  if (q.trim()) params.set("q", q.trim());

  const places = useQuery({
    queryKey: ["admin-places", params.toString()],
    queryFn: () => apiFetch<AdminPlacesResponse>(`/api/admin/places?${params}`),
  });

  const refresh = () => queryClient.invalidateQueries({ queryKey: ["admin-places"] });

  const [seedMessage, setSeedMessage] = useState<string | null>(null);
  const seedContent = useMutation({
    mutationFn: () => apiFetch<ContentSeedResult>("/api/admin/content/tbilisi", { method: "POST" }),
    onSuccess: (r) => {
      setSeedMessage(
        `Places: ${r.placesAdded} new, ${r.placesUpdated} refreshed, ${r.placesSkippedEdited} left alone (you edited them). ${r.importedDuplicatesHidden} imported copies switched off. ${r.toursSaved} tours saved.`,
      );
      void refresh();
      void queryClient.invalidateQueries({ queryKey: ["tours"] });
      void queryClient.invalidateQueries({ queryKey: ["tour"] });
    },
    onError: (e) => setSeedMessage(e instanceof Error ? e.message : "Could not load the content."),
  });

  const importOsm = useMutation({
    mutationFn: () =>
      apiFetch<OsmImportResult>(`/api/admin/places/import-osm?city=${importCity}`, {
        method: "POST",
      }),
    onSuccess: (r) => {
      setImportMessage(`Found ${r.found} places: ${r.added} new, ${r.updated} updated.`);
      void refresh();
    },
    onError: (e) => setImportMessage(e instanceof Error ? e.message : "Import failed."),
  });

  const toggle = useMutation({
    mutationFn: async (p: AdminPlace) => {
      const body: PlaceUpsert = { ...p, isActive: !p.isActive };
      return apiFetch(`/api/admin/places/${p.id}`, { method: "PUT", json: body });
    },
    onSuccess: () => void refresh(),
  });

  return (
    <>
      <p className="text-[15px] text-muted-foreground">
        Add hand-picked places (they are preferred) and import named places from OpenStreetMap.
        Quests are chosen from active places only.
      </p>

      <div className="mt-4 flex flex-wrap items-end gap-2 rounded-2xl border border-border bg-card p-3">
        <div className="min-w-0 flex-1">
          <label htmlFor="import-city" className={label}>
            Import from OpenStreetMap
          </label>
          <select
            id="import-city"
            value={importCity}
            onChange={(e) => setImportCity(e.target.value)}
            className={field}
          >
            {cities.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name.en}
              </option>
            ))}
          </select>
        </div>
        <button
          type="button"
          disabled={importOsm.isPending}
          onClick={() => {
            setImportMessage(null);
            importOsm.mutate();
          }}
          className="inline-flex h-11 items-center gap-2 rounded-xl border border-border px-4 text-sm font-semibold transition-colors hover:bg-secondary disabled:opacity-60"
        >
          <Download className="size-4" aria-hidden />{" "}
          {importOsm.isPending ? "Importing…" : "Import"}
        </button>
        {importMessage && (
          <p role="status" className="w-full text-sm text-muted-foreground">
            {importMessage}
          </p>
        )}
      </div>

      <div className="mt-3 flex flex-wrap items-center gap-2 rounded-2xl border border-border bg-card p-3">
        <div className="min-w-0 flex-1">
          <p className="text-sm font-semibold">Curated Tbilisi content</p>
          <p className="text-[13px] text-muted-foreground">
            38 hand-picked places and 6 tours. Safe to run again: places you edited are kept.
          </p>
        </div>
        <button
          type="button"
          disabled={seedContent.isPending}
          onClick={() => {
            setSeedMessage(null);
            seedContent.mutate();
          }}
          className="inline-flex h-11 items-center gap-2 rounded-xl border border-border px-4 text-sm font-semibold transition-colors hover:bg-secondary disabled:opacity-60"
        >
          <Download className="size-4" aria-hidden /> {seedContent.isPending ? "Loading…" : "Load"}
        </button>
        {seedMessage && (
          <p role="status" className="w-full text-sm text-muted-foreground">
            {seedMessage}
          </p>
        )}
      </div>

      <div className="mt-3 grid grid-cols-2 gap-2">
        <select
          aria-label="City"
          value={city}
          onChange={(e) => setCity(e.target.value)}
          className={field}
        >
          <option value="">All cities</option>
          {cities.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name.en}
            </option>
          ))}
        </select>
        <select
          aria-label="Source"
          value={source}
          onChange={(e) => setSource(e.target.value)}
          className={field}
        >
          <option value="">All sources</option>
          <option value="curated">Hand-made</option>
          <option value="osm">OpenStreetMap</option>
        </select>
        <select
          aria-label="Status"
          value={active}
          onChange={(e) => setActive(e.target.value)}
          className={field}
        >
          <option value="true">Active</option>
          <option value="false">Switched off</option>
          <option value="">Both</option>
        </select>
        <input
          aria-label="Search by title"
          value={q}
          onChange={(e) => setQ(e.target.value)}
          placeholder="Search by title"
          className={field}
        />
      </div>

      <div className="mb-2 mt-4 flex items-center justify-between">
        <p className="text-sm text-muted-foreground">
          {places.data
            ? `${places.data.items.length} of ${places.data.total} places`
            : places.isLoading
              ? "Loading…"
              : ""}
        </p>
        <button
          type="button"
          onClick={() => setEditing("new")}
          className="inline-flex h-11 items-center gap-2 rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground"
        >
          <Plus className="size-4" aria-hidden /> Add place
        </button>
      </div>

      {places.isError && <p className="text-sm text-destructive">Couldn't load places.</p>}
      <ul className="space-y-2 pb-6">
        {places.data?.items.map((p) => (
          <li
            key={p.id}
            className={cn(
              "rounded-2xl border border-border bg-card p-3",
              !p.isActive && "opacity-60",
            )}
          >
            <div className="flex items-start gap-3">
              <MapPin className="mt-0.5 size-5 shrink-0 text-primary" aria-hidden />
              <div className="min-w-0 flex-1">
                <p className="truncate text-[15px] font-semibold">{p.titleEn || p.titleKa}</p>
                {p.titleKa && p.titleKa !== p.titleEn && (
                  <p className="truncate text-[13px] text-muted-foreground">{p.titleKa}</p>
                )}
                <p className="mt-1 text-xs text-muted-foreground">
                  {getCity(p.cityId).name.en} · {p.category} ·{" "}
                  {p.source === "curated" ? "hand-made" : "OpenStreetMap"} · {p.radiusMeters} m ·{" "}
                  {p.lat.toFixed(5)}, {p.lng.toFixed(5)}
                </p>
              </div>
            </div>
            <div className="mt-2 flex gap-2">
              <button
                type="button"
                onClick={() => setEditing(p)}
                className="inline-flex h-10 items-center gap-1.5 rounded-xl border border-border px-3 text-sm font-medium hover:bg-secondary"
              >
                <Pencil className="size-4" aria-hidden /> Edit
              </button>
              <button
                type="button"
                disabled={toggle.isPending}
                onClick={() => toggle.mutate(p)}
                className="inline-flex h-10 items-center gap-1.5 rounded-xl border border-border px-3 text-sm font-medium hover:bg-secondary disabled:opacity-60"
              >
                <Power className="size-4" aria-hidden /> {p.isActive ? "Switch off" : "Switch on"}
              </button>
            </div>
          </li>
        ))}
        {places.data && places.data.items.length === 0 && (
          <li className="rounded-2xl border border-dashed border-border p-5 text-center text-sm text-muted-foreground">
            No places match. Add one, or import from OpenStreetMap above.
          </li>
        )}
      </ul>

      <PlaceDialog
        editing={editing}
        defaultCity={city || importCity}
        onClose={() => setEditing(null)}
        onSaved={() => {
          setEditing(null);
          void refresh();
        }}
      />
    </>
  );
}

function PlaceDialog({
  editing,
  defaultCity,
  onClose,
  onSaved,
}: {
  editing: AdminPlace | "new" | null;
  defaultCity: string;
  onClose: () => void;
  onSaved: () => void;
}) {
  const [draft, setDraft] = useState<Draft>(emptyDraft(defaultCity));
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [openedFor, setOpenedFor] = useState<AdminPlace | "new" | null>(null);

  // Load the draft whenever the dialog opens for a different place.
  if (editing !== openedFor) {
    setOpenedFor(editing);
    if (editing) {
      setDraft(editing === "new" ? emptyDraft(defaultCity) : draftFrom(editing));
      setError(null);
    }
  }

  const set = <K extends keyof Draft>(key: K, value: Draft[K]) =>
    setDraft((d) => ({ ...d, [key]: value }));

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (draft.lat === null || draft.lng === null)
      return setError("Click the map to choose the place's position.");
    setSaving(true);
    setError(null);
    const body: PlaceUpsert = {
      cityId: draft.cityId,
      titleEn: draft.titleEn,
      titleKa: draft.titleKa,
      descriptionEn: draft.descriptionEn,
      descriptionKa: draft.descriptionKa,
      hintEn: draft.hintEn,
      hintKa: draft.hintKa,
      category: draft.category,
      lat: draft.lat,
      lng: draft.lng,
      radiusMeters: Number(draft.radiusMeters) || 0,
      isActive: draft.isActive,
    };
    try {
      if (editing === "new") await apiFetch("/api/admin/places", { method: "POST", json: body });
      else if (editing)
        await apiFetch(`/api/admin/places/${editing.id}`, { method: "PUT", json: body });
      onSaved();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Couldn't save the place.");
    } finally {
      setSaving(false);
    }
  }

  const center = getCity(draft.cityId).center;

  return (
    <Dialog open={editing !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="surface-card max-h-[92dvh] max-w-lg overflow-y-auto rounded-3xl p-5">
        <DialogHeader>
          <DialogTitle className="font-display text-xl">
            {editing === "new" ? "Add a place" : "Edit place"}
          </DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-3">
          <div className="grid grid-cols-2 gap-2">
            <div>
              <label htmlFor="p-city" className={label}>
                City
              </label>
              <select
                id="p-city"
                value={draft.cityId}
                onChange={(e) => set("cityId", e.target.value)}
                className={field}
              >
                {cities.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name.en}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label htmlFor="p-cat" className={label}>
                Category
              </label>
              <select
                id="p-cat"
                value={draft.category}
                onChange={(e) => set("category", e.target.value)}
                className={field}
              >
                {CATEGORIES.map((c) => (
                  <option key={c} value={c}>
                    {c}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="grid grid-cols-2 gap-2">
            <div>
              <label htmlFor="p-title-en" className={label}>
                Title (English)
              </label>
              <input
                id="p-title-en"
                value={draft.titleEn}
                onChange={(e) => set("titleEn", e.target.value)}
                className={field}
              />
            </div>
            <div>
              <label htmlFor="p-title-ka" className={label}>
                Title (Georgian)
              </label>
              <input
                id="p-title-ka"
                value={draft.titleKa}
                onChange={(e) => set("titleKa", e.target.value)}
                className={field}
              />
            </div>
            <div>
              <label htmlFor="p-desc-en" className={label}>
                What to do (English)
              </label>
              <textarea
                id="p-desc-en"
                value={draft.descriptionEn}
                onChange={(e) => set("descriptionEn", e.target.value)}
                className={area}
              />
            </div>
            <div>
              <label htmlFor="p-desc-ka" className={label}>
                What to do (Georgian)
              </label>
              <textarea
                id="p-desc-ka"
                value={draft.descriptionKa}
                onChange={(e) => set("descriptionKa", e.target.value)}
                className={area}
              />
            </div>
            <div>
              <label htmlFor="p-hint-en" className={label}>
                Hint (English)
              </label>
              <input
                id="p-hint-en"
                value={draft.hintEn}
                onChange={(e) => set("hintEn", e.target.value)}
                className={field}
              />
            </div>
            <div>
              <label htmlFor="p-hint-ka" className={label}>
                Hint (Georgian)
              </label>
              <input
                id="p-hint-ka"
                value={draft.hintKa}
                onChange={(e) => set("hintKa", e.target.value)}
                className={field}
              />
            </div>
          </div>

          <div>
            <span className={label}>Position: click the map, or drag the pin</span>
            <ClientOnly fallback={<div className="h-56 rounded-2xl bg-card" />}>
              <PlacePicker
                key={editing === "new" ? "new" : (editing?.id ?? "none")}
                fallbackCenter={center}
                lat={draft.lat}
                lng={draft.lng}
                onChange={(lat, lng) => setDraft((d) => ({ ...d, lat, lng }))}
              />
            </ClientOnly>
            <p className="mt-1 text-xs text-muted-foreground">
              {draft.lat !== null && draft.lng !== null
                ? `${draft.lat.toFixed(6)}, ${draft.lng.toFixed(6)}`
                : "No position chosen yet."}
            </p>
          </div>

          <div className="grid grid-cols-2 items-end gap-2">
            <div>
              <label htmlFor="p-radius" className={label}>
                How close the player must be (20 to 500 m)
              </label>
              <input
                id="p-radius"
                type="number"
                min={20}
                max={500}
                value={draft.radiusMeters}
                onChange={(e) => set("radiusMeters", e.target.value)}
                className={field}
              />
            </div>
            <label className="flex h-11 items-center gap-2 text-sm font-medium">
              <input
                type="checkbox"
                checked={draft.isActive}
                onChange={(e) => set("isActive", e.target.checked)}
                className="size-4"
              />
              Active (can be chosen for quests)
            </label>
          </div>

          {error && (
            <p role="alert" className="text-sm text-destructive">
              {error}
            </p>
          )}
          <button
            type="submit"
            disabled={saving}
            className="h-12 w-full rounded-2xl bg-primary font-display text-base font-semibold text-primary-foreground disabled:opacity-60"
          >
            {saving ? "Saving…" : "Save place"}
          </button>
        </form>
      </DialogContent>
    </Dialog>
  );
}
