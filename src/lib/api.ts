/**
 * Tiny client for the Lantern API (the C# backend in /backend).
 *
 * Sign-in: the server keeps the player signed in with an httpOnly cookie that JavaScript cannot read. The app only ever
 * holds a short-lived access token, in memory (never in localStorage), and asks /api/auth/refresh for a new one when
 * it is missing (after a reload) or has expired.
 */

// VITE_API_URL set to "" (the production build) means the API is on the same address as the website.
// Not set at all (a plain `npm run dev` without a .env) falls back to the local API.
const configuredApiUrl = import.meta.env["VITE_API_URL"] as string | undefined;
export const API_URL: string =
  configuredApiUrl === undefined ? "http://localhost:5080" : configuredApiUrl.replace(/\/+$/, "");

// ---- access token (memory only) ----

let accessToken: string | null = null;

export function getToken(): string | null {
  return accessToken;
}

type TokenListener = () => void;
const listeners = new Set<TokenListener>();

/** Called whenever the token changes (sign-in, sign-out, or the session ended). */
export function onTokenChange(listener: TokenListener): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

export function setToken(token: string | null): void {
  accessToken = token;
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

type Init = Omit<RequestInit, "body"> & { json?: unknown; form?: FormData; noRefresh?: boolean };

let refreshing: Promise<AuthResponse | null> | null = null;

/**
 * Asks the server for a new access token using the session cookie. Resolves null if there is no valid session.
 * Several callers at once share one request (the cookie is swapped for a new one each time, so parallel calls would clash).
 */
export function refreshSession(): Promise<AuthResponse | null> {
  refreshing ??= (async () => {
    let response: Response;
    try {
      response = await fetch(`${API_URL}/api/auth/refresh`, {
        method: "POST",
        credentials: "include",
      });
    } catch {
      throw new ApiError(0, "Can't reach the server. Check your connection and try again.");
    }
    if (!response.ok) {
      setToken(null);
      return null;
    }
    const auth = (await response.json()) as AuthResponse;
    setToken(auth.token);
    return auth;
  })().finally(() => {
    refreshing = null;
  });
  return refreshing;
}

export async function apiFetch<T = void>(path: string, init: Init = {}): Promise<T> {
  const { json, form, headers, noRefresh, ...rest } = init;
  const token = getToken();
  const finalHeaders = new Headers(headers);
  if (json !== undefined) finalHeaders.set("Content-Type", "application/json");
  if (token) finalHeaders.set("Authorization", `Bearer ${token}`);

  let response: Response;
  try {
    response = await fetch(`${API_URL}${path}`, {
      ...rest,
      credentials: "include", // the session cookie travels with every call to our own API
      headers: finalHeaders,
      ...(json !== undefined ? { body: JSON.stringify(json) } : {}),
      ...(form !== undefined ? { body: form } : {}), // the browser sets the multipart Content-Type itself
    });
  } catch {
    throw new ApiError(0, "Can't reach the server. Check your connection and try again.");
  }

  if (!response.ok) {
    // The access token ran out (they last 15 minutes): get a new one from the session cookie and try once more.
    // (Network errors above keep the session; only a real "no" from the server ends it.)
    if (response.status === 401 && token && !noRefresh && !path.startsWith("/api/auth/")) {
      const renewed = await refreshSession();
      if (renewed) return apiFetch<T>(path, { ...init, noRefresh: true });
      throw new ApiError(401, "Please sign in again.");
    }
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

export type TourSummary = {
  slug: string;
  title: LocalizedText;
  description: LocalizedText;
  minutes: number;
  stopCount: number;
  visitedCount: number;
};

export type TourStop = { position: number; place: PlaceDto; visited: boolean };

export type TourDto = {
  slug: string;
  title: LocalizedText;
  description: LocalizedText;
  minutes: number;
  stops: TourStop[];
};

export type ContentSeedResult = {
  placesAdded: number;
  placesUpdated: number;
  placesSkippedEdited: number;
  importedDuplicatesHidden: number;
  toursSaved: number;
};

export type SeasonDto = {
  id: string;
  name: string;
  startsOn: string;
  endsOn: string;
  prize: string | null;
  daysLeft: number;
};

export type LeaderboardInfo = {
  today: string;
  weekFrom: string;
  weekTo: string;
  season: SeasonDto | null;
};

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
