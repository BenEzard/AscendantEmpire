import { http } from "@/api/http";
import { getAuth, setAuth } from "@/api/authToken";
import type { PermissionType } from "@/features/system/types/Permission";

// Mirrors the API's IAuthTokenResult (camelCased by ASP.NET's JSON serializer).
type AuthTokenResult = {
  token: string;
  refreshToken?: string | null;
  username: string;
  gameId?: number | null;
  playerId?: number | null;
  permissions: PermissionType[];
};

/** The outcome of a Microsoft sign-in: signed straight in, or the identity has no account yet and the Player must choose a username. */
export type MicrosoftSignInResult = { status: "signedIn"; auth: AuthTokenResult } | { status: "usernameRequired" };

/** Stores a fresh user-scoped token pair, as every way of signing in does. */
function storeUserAuth(data: AuthTokenResult): void {
  setAuth({ token: data.token, refreshToken: data.refreshToken, username: data.username, permissions: data.permissions });
}

/**
 * Exchange a Microsoft access token for the app's own tokens. 202 means the Microsoft identity has no account yet, so a username is needed; 200 means it
 * is linked, and the tokens are stored as login stores them.
 */
export async function microsoftSignIn(accessToken: string): Promise<MicrosoftSignInResult> {
  const response = await http.post<AuthTokenResult>("/auth/microsoft", { accessToken }, { skipAuthRedirect: true });

  if (response.status === 202) {
    return { status: "usernameRequired" };
  }

  storeUserAuth(response.data);
  return { status: "signedIn", auth: response.data };
}

/** Finish a first Microsoft sign-in: create the account under the chosen username, link it to the Microsoft identity, and store its tokens.
 * An identity that is already linked signs its existing account in instead.
 */
export async function completeMicrosoftSignUp(accessToken: string, username: string, email?: string): Promise<AuthTokenResult> {
  const { data } = await http.post<AuthTokenResult>("/auth/microsoft/complete", { accessToken, username, email }, { skipAuthRedirect: true });
  storeUserAuth(data);
  return data;
}

/**
 * Create a new account. On success the returned access + refresh tokens are stored and the user
 * is considered logged in (but hasn't entered a game yet).
 */
export async function register(username: string, password: string, email?: string): Promise<AuthTokenResult> {
  const { data } = await http.post<AuthTokenResult>("/auth/register", { username, password, email });
  setAuth({ token: data.token, refreshToken: data.refreshToken, username: data.username, permissions: data.permissions });
  return data;
}

/**
 * Log in with username + password. On success the access + refresh tokens are stored.
 */
export async function login(username: string, password: string): Promise<AuthTokenResult> {
  const { data } = await http.post<AuthTokenResult>("/auth/login", { username, password });
  setAuth({ token: data.token, refreshToken: data.refreshToken, username: data.username, permissions: data.permissions });
  return data;
}

/**
 * Enter a specific game. Requires being logged in already; swaps the stored user token for a
 * game token that carries the game id and the player the user controls in it. The refresh token
 * is unchanged (same session), so we keep the one we already hold.
 */
export async function enterGame(gameId: number): Promise<AuthTokenResult> {
  const { data } = await http.post<AuthTokenResult>("/auth/enter-game", { gameId });
  const existingRefreshToken = getAuth()?.refreshToken ?? null;
  // Note this rebuilds the state field by field rather than spreading the old one, so any field added to
  // AuthState has to be listed here too or it is silently dropped on entering a game.
  setAuth({
    token: data.token,
    refreshToken: existingRefreshToken,
    username: data.username,
    gameId: data.gameId,
    playerId: data.playerId,
    permissions: data.permissions,
  });
  return data;
}

/**
 * Revoke the current session server-side, then clear local auth. Best-effort: even if the call
 * fails (e.g. the access token already expired) the caller still clears local state.
 */
export async function logout(): Promise<void> {
  await http.post("/auth/logout");
}
