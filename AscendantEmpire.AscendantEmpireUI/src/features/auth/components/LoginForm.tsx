import { useState, type FormEvent } from "react";
import { Alert, Button, Spinner } from "@/components/ui";
import { completeMicrosoftSignUp, login, microsoftSignIn, register } from "../api/authApi";
import { acquireMicrosoftAccessToken, isMicrosoftSignInConfigured } from "../api/msalClient";
import { ApiError } from "@/api/http";

type Mode = "login" | "register" | "chooseUsername";

const POPUP_BLOCKED_MESSAGE = "Your browser blocked the Microsoft sign-in window. Allow pop-ups for this site and try again.";
const MICROSOFT_FAILED_MESSAGE = "Microsoft sign-in failed. Please try again.";
const MICROSOFT_REFUSED_MESSAGE = "Microsoft sign-in couldn't be verified. Please try again.";
const GENERIC_ERROR_MESSAGE = "Something went wrong. Please try again.";

/** Turns a failed Microsoft sign-in into the card's message, or null when there is nothing to say.
 * MSAL errors are recognised by their `errorCode` rather than `instanceof`, so a test can fake one with a plain object.
 */
function describeMicrosoftError(err: unknown): string | null {
  const errorCode = typeof err === "object" && err !== null && "errorCode" in err ? String(err.errorCode) : null;

  if (errorCode === "user_cancelled") {
    return null;
  }

  if (errorCode === "popup_window_error") {
    return POPUP_BLOCKED_MESSAGE;
  }

  if (errorCode !== null) {
    return MICROSOFT_FAILED_MESSAGE;
  }

  // A 401 here means the API refused the Microsoft token, and it carries no body worth showing.
  if (err instanceof ApiError && err.status === 401) {
    return MICROSOFT_REFUSED_MESSAGE;
  }

  return err instanceof Error ? err.message : GENERIC_ERROR_MESSAGE;
}

export interface LoginFormProps {
  /** Called after a successful login or registration, with the authenticated username. */
  onAuthenticated: (username: string) => void;
}

/**
 * Centered login / register card shown when the user has no token.
 * Toggles between logging in to an existing account and creating a new one.
 */
export default function LoginForm({ onAuthenticated }: LoginFormProps) {
  const [mode, setMode] = useState<Mode>("login");
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [email, setEmail] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const isRegister = mode === "register";
  const isChoosingUsername = mode === "chooseUsername";

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);

    try {
      if (isChoosingUsername) {
        // MSAL answers this second request silently from its cache, so no popup opens.
        const accessToken = await acquireMicrosoftAccessToken();
        const result = await completeMicrosoftSignUp(accessToken, username.trim(), email.trim() || undefined);

        onAuthenticated(result.username);
        return;
      }

      const result = isRegister ? await register(username.trim(), password, email.trim() || undefined) : await login(username.trim(), password);

      onAuthenticated(result.username);
    } catch (err) {
      // The http interceptor already turned server errors into a readable message.
      setError(err instanceof Error ? err.message : "Something went wrong. Please try again.");
    } finally {
      setSubmitting(false);
    }
  };

  const handleMicrosoftSignIn = async () => {
    setError(null);
    setSubmitting(true);

    try {
      const accessToken = await acquireMicrosoftAccessToken();
      const result = await microsoftSignIn(accessToken);

      if (result.status === "signedIn") {
        onAuthenticated(result.auth.username);
        return;
      }

      setMode("chooseUsername");
    } catch (err) {
      setError(describeMicrosoftError(err));
    } finally {
      setSubmitting(false);
    }
  };

  const switchMode = () => {
    setMode(isRegister ? "login" : "register");
    setError(null);
  };

  const cancelMicrosoftSignUp = () => {
    setMode("login");
    setError(null);
  };

  const subtitle = isChoosingUsername
    ? "Choose a username to finish signing in with Microsoft."
    : isRegister
      ? "Create an account to play."
      : "Log in to play.";
  const submitLabel = isChoosingUsername ? "Continue" : isRegister ? "Create account" : "Log in";

  // Explicit bg/text colours: the global :root default text colour is white, so without these
  // the typed value would be white-on-white and invisible in the input.
  const inputClass = "w-full rounded-md border border-slate-300 bg-white px-2 py-2 text-sm text-slate-900";

  return (
    <div className="flex min-h-screen items-center justify-center bg-slate-50 px-4">
      <form onSubmit={handleSubmit} className="w-full max-w-sm rounded-lg border border-slate-200 bg-white p-6 shadow-sm">
        <h1 className="mb-1 text-xl font-semibold text-slate-800">Ascendant Empire</h1>
        <p className="mb-4 text-sm text-slate-500">{subtitle}</p>

        {error && (
          <Alert variant="danger" className="mb-3">
            {error}
          </Alert>
        )}

        <label className="mb-3 block">
          <span className="mb-1 block text-sm font-medium text-slate-700">Username</span>
          <input className={inputClass} value={username} onChange={(e) => setUsername(e.target.value)} autoComplete="username" autoFocus required />
        </label>

        {(isRegister || isChoosingUsername) && (
          <label className="mb-3 block">
            <span className="mb-1 block text-sm font-medium text-slate-700">Email (optional)</span>
            <input className={inputClass} type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="email" />
          </label>
        )}

        {!isChoosingUsername && (
          <label className="mb-4 block">
            <span className="mb-1 block text-sm font-medium text-slate-700">Password</span>
            <input
              className={inputClass}
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              autoComplete={isRegister ? "new-password" : "current-password"}
              required
            />
          </label>
        )}

        <Button type="submit" variant="primary" className="w-full" disabled={submitting}>
          {submitting ? <Spinner size="sm" /> : submitLabel}
        </Button>

        {!isChoosingUsername && isMicrosoftSignInConfigured() && (
          <Button type="button" variant="secondary" className="mt-2 w-full" disabled={submitting} onClick={handleMicrosoftSignIn}>
            Sign in with Microsoft
          </Button>
        )}

        <div className="mt-4 text-center text-sm text-slate-500">
          {isChoosingUsername ? (
            <button
              type="button"
              className="font-medium text-[var(--bs-primary)] hover:underline disabled:opacity-50"
              onClick={cancelMicrosoftSignUp}
              disabled={submitting}>
              Back to log in
            </button>
          ) : (
            <>
              {isRegister ? "Already have an account?" : "Need an account?"}{" "}
              <button type="button" className="font-medium text-[var(--bs-primary)] hover:underline disabled:opacity-50" onClick={switchMode} disabled={submitting}>
                {isRegister ? "Log in" : "Register"}
              </button>
            </>
          )}
        </div>
      </form>
    </div>
  );
}
