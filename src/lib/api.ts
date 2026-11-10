/**
 * Tiny client for the Lantern API (the C# backend in /backend).
 * Sends the player's JWT as a Bearer token and turns error responses into ApiError.
 */

const TOKEN_KEY = "lantern.token";

export const API_URL: string =
  (import.meta.env["VITE_API_URL"] as string | undefined)?.replace(/\/+$/, "") ||
  "http://localhost:5080";

// ---- token storage (localStorage; guarded because the app is also rendered on the server) ----

export function getToken(): string | null {
  if (typeof window === "undefined") return null;
  try {
    return window.localStorage.getItem(TOKEN_KEY);
  } catch {
    return null;
  }
}

type TokenListener = () => void;
const listeners = new Set<TokenListener>();

/** Called whenever the token changes (sign-in, sign-out, or the server rejected it). */
export function onTokenChange(listener: TokenListener): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

export function setToken(token: string | null): void {
  if (typeof window === "undefined") return;
  try {
    if (token) window.localStorage.setItem(TOKEN_KEY, token);
    else window.localStorage.removeItem(TOKEN_KEY);
  } catch {
    /* storage unavailable: the player simply stays signed out */
  }
  listeners.forEach((l) => l());
}

// ---- requests ----

export class ApiError extends Error {
  /** HTTP status, or 0 when the server could not be reached at all. */
  readonly status: number;
  /** A machine-readable reason some answers carry, e.g. "email_not_confirmed". */
  readonly code: string | undefined;
  constructor(status: number, message: string, code?: string) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.code = code;
  }
}

type Init = Omit<RequestInit, "body"> & { json?: unknown; form?: FormData };

export async function apiFetch<T = void>(path: string, init: Init = {}): Promise<T> {
  const { json, form, headers, ...rest } = init;
  const token = getToken();
  const finalHeaders = new Headers(headers);
  if (json !== undefined) finalHeaders.set("Content-Type", "application/json");
  if (token) finalHeaders.set("Authorization", `Bearer ${token}`);

  let response: Response;
  try {
    response = await fetch(`${API_URL}${path}`, {
      ...rest,
      headers: finalHeaders,
      ...(json !== undefined ? { body: JSON.stringify(json) } : {}),
      ...(form !== undefined ? { body: form } : {}), // the browser sets the multipart Content-Type itself
    });
  } catch {
    throw new ApiError(0, "Can't reach the server. Check your connection and try again.");
  }

  if (!response.ok) {
    // The server said the token is no good: forget it. (Network errors above keep the token.)
    if (response.status === 401 && token) setToken(null);
    let message = `Request failed (${response.status}).`;
    let code: string | undefined;
    try {
      const problem = (await response.json()) as { title?: string; detail?: string; code?: string };
      message = problem.detail ?? problem.title ?? message;
      code = problem.code;
    } catch {
      /* not JSON */
    }
    throw new ApiError(response.status, message, code);
  }

  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}

// ---- response shapes (mirror backend/Lantern.Api/Dtos/Dtos.cs) ----

export type AuthResponse = { token: string; user: { id: string; email: string } };

export type AuthOptions = { inviteRequired: boolean };

export type InviteDto = {
  id: string;
  code: string;
  maxUses: number;
  usedCount: number;
  note: string;
  createdAt: string;
  expiresAt: string | null;
  isActive: boolean;
};

/** What sign-up answers while the address still has to be confirmed by email (HTTP 202). */
export type ConfirmationRequired = { confirmationRequired: true; email: string };

export type LocalizedText = { ka: string; en: string };

export type PlaceDto = {
  id: string;
  title: LocalizedText;
  description: LocalizedText;
  hint: LocalizedText;
  category: string;
  lat: number;
  lng: number;
  radiusMeters: number;
  source: "curated" | "osm";
};

export type QuestDto = {
  id: string;
  difficulty: "easy" | "medium" | "hard";
  points: number;
  status: "open" | "completed";
  distanceMeters: number;
  place: PlaceDto;
};

export type TodayQuestsResponse = { date: string; quests: QuestDto[] };

// ---- admin: places ----

export type AdminPlace = {
  id: string;
  cityId: string;
  source: "curated" | "osm";
  osmId: string | null;
  titleKa: string;
  titleEn: string;
  descriptionKa: string;
  descriptionEn: string;
  hintKa: string;
  hintEn: string;
  category: string;
  lat: number;
  lng: number;
  radiusMeters: number;
  isActive: boolean;
};

export type AdminPlacesResponse = { total: number; items: AdminPlace[] };

export type PlaceUpsert = Omit<AdminPlace, "id" | "source" | "osmId">;

export type OsmImportResult = { found: number; added: number; updated: number };

export type MeResponse = {
  id: string;
  email: string;
  nickname: string | null;
  cityId: string;
  points: number;
  streak: number;
  km: number;
  onboarded: boolean;
  completed: string[];
  isAdmin: boolean;
};

// ---- submitting a proof photo ----

export type SubmissionRejectReason =
  | "too_far"
  | "gps_inaccurate"
  | "photo_reused"
  | "photo_rejected"
  | "unreadable_image"
  | "already_done"
  | "not_today"
  | "too_many_attempts";

/** The server's answer to POST /api/quests/{id}/submit (mirrors SubmissionOutcome in the backend). */
export type SubmissionOutcome = {
  status: "approved" | "rejected";
  reason: SubmissionRejectReason | null;
  message: string;
  distanceMeters: number | null;
  allowedMeters: number | null;
  pointsAwarded: number;
  pointsBefore: number;
  pointsTotal: number;
  streak: number;
  km: number;
  summary: string | null;
  submissionId: string | null;
};
