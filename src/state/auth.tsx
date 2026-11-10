import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useRef,
  useState,
  type ReactNode,
} from "react";
import { useQueryClient } from "@tanstack/react-query";
import {
  API_URL,
  ApiError,
  apiFetch,
  getToken,
  onTokenChange,
  refreshSession,
  setToken,
  type AuthResponse,
  type ConfirmationRequired,
  type MeResponse,
} from "@/lib/api";

export type User = { id: string; email: string };

type AuthCtx = {
  user: User | null;
  /** True until we know whether the saved token is still good. */
  loading: boolean;
  signInWithEmail: (email: string, password: string) => Promise<AuthResult>;
  /** With email confirmation on, success means "check your inbox" (`needsConfirmation`), not signed in yet. */
  signUpWithEmail: (email: string, password: string, inviteCode?: string) => Promise<AuthResult>;
  /** Opens the link from the confirmation email; signs the player in. Resolves with an error message or null. */
  confirmEmail: (email: string, token: string) => Promise<string | null>;
  /** Leaves the page for Google. Resolves with an error message only if that is not possible. */
  signInWithGoogle: (inviteCode?: string) => Promise<string | null>;
  /** Used by /auth/callback after Google sends the player back: the session cookie is already set. */
  completeExternalLogin: () => Promise<string | null>;
  signOut: () => Promise<void>;
};

/** error: message to show; needsConfirmation: the account exists but its email is not confirmed yet. */
export type AuthResult = { error: string | null; needsConfirmation?: boolean };

const AuthContext = createContext<AuthCtx | null>(null);

const messageOf = (e: unknown) => (e instanceof Error ? e.message : "Something went wrong.");

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [user, setUser] = useState<User | null>(null);
  const [loading, setLoading] = useState(true);
  const retryTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  // Work out who is signed in: the browser's session cookie buys an access token. No session (401) means signed out;
  // if the API simply can't be reached we try again a few times.
  const bootstrap = useCallback(async (attempt = 0) => {
    try {
      const auth = await refreshSession();
      setUser(auth ? { id: auth.user.id, email: auth.user.email } : null);
      setLoading(false);
    } catch {
      setLoading(false);
      if (attempt < 3)
        retryTimer.current = setTimeout(() => void bootstrap(attempt + 1), 2000 * 2 ** attempt);
    }
  }, []);

  useEffect(() => {
    void bootstrap();
    // If the session ends (sign-out, or the server rejected it), the user is gone too.
    const off = onTokenChange(() => {
      if (!getToken()) setUser(null);
    });
    return () => {
      off();
      clearTimeout(retryTimer.current);
    };
  }, [bootstrap]);

  const finishSignIn = useCallback((auth: AuthResponse) => {
    setToken(auth.token);
    setUser({ id: auth.user.id, email: auth.user.email });
    setLoading(false);
  }, []);

  const signInWithEmail = useCallback(
    async (email: string, password: string): Promise<AuthResult> => {
      try {
        finishSignIn(
          await apiFetch<AuthResponse>("/api/auth/login", {
            method: "POST",
            json: { email, password },
          }),
        );
        return { error: null };
      } catch (e) {
        if (e instanceof ApiError && e.code === "email_not_confirmed")
          return { error: e.message, needsConfirmation: true };
        return { error: messageOf(e) };
      }
    },
    [finishSignIn],
  );

  const signUpWithEmail = useCallback(
    async (email: string, password: string, inviteCode?: string): Promise<AuthResult> => {
      try {
        const result = await apiFetch<AuthResponse | ConfirmationRequired>("/api/auth/register", {
          method: "POST",
          json: { email, password, inviteCode: inviteCode?.trim() || null },
        });
        if ("confirmationRequired" in result) return { error: null, needsConfirmation: true };
        finishSignIn(result);
        return { error: null };
      } catch (e) {
        return { error: messageOf(e) };
      }
    },
    [finishSignIn],
  );

  const confirmEmail = useCallback(
    async (email: string, token: string) => {
      try {
        finishSignIn(
          await apiFetch<AuthResponse>("/api/auth/confirm-email", {
            method: "POST",
            json: { email, token },
          }),
        );
        return null;
      } catch (e) {
        return messageOf(e);
      }
    },
    [finishSignIn],
  );

  const signInWithGoogle = useCallback(async (inviteCode?: string) => {
    const invite = inviteCode?.trim() ? `&inviteCode=${encodeURIComponent(inviteCode.trim())}` : "";
    const url = `${API_URL}/api/auth/google?returnUrl=${encodeURIComponent(window.location.origin)}${invite}`;
    try {
      // Ask first without following the redirect: a redirect means Google is set up;
      // anything else is the server explaining why it is not.
      const probe = await fetch(url, { redirect: "manual" });
      if (probe.type !== "opaqueredirect" && probe.status !== 0) {
        const problem = (await probe.json().catch(() => null)) as { title?: string } | null;
        return problem?.title ?? "Google sign-in isn't available right now.";
      }
    } catch {
      return "Can't reach the server. Check your connection and try again.";
    }
    window.location.href = url;
    return null;
  }, []);

  const completeExternalLogin = useCallback(async () => {
    try {
      const auth = await refreshSession();
      if (!auth) return "Sign-in did not finish. Please try again.";
      setUser({ id: auth.user.id, email: auth.user.email });
      setLoading(false);
      return null;
    } catch (e) {
      return messageOf(e);
    }
  }, []);

  const signOut = useCallback(async () => {
    // End the session on the server (it removes the cookie); do not let a network hiccup keep the player signed in here.
    await apiFetch("/api/auth/logout", { method: "POST" }).catch(() => undefined);
    setToken(null);
    setUser(null);
    queryClient.removeQueries({ queryKey: ["my-nickname"] });
  }, [queryClient]);

  const value: AuthCtx = {
    user,
    loading,
    signInWithEmail,
    signUpWithEmail,
    confirmEmail,
    signInWithGoogle,
    completeExternalLogin,
    signOut,
  };

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used inside AuthProvider");
  return ctx;
}
