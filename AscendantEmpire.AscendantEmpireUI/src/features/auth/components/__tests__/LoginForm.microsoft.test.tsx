// Microsoft sign-in on the login card.
//
// msalClient and authApi are both mocked, so what is pinned is the card's side: which outcome leads where, and what the player is told when the popup or the
// API refuses. MSAL errors are faked as plain objects carrying `errorCode`, which is all the card reads.

import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import { ApiError } from "@/api/http";
import LoginForm from "../LoginForm";

const isMicrosoftSignInConfigured = vi.hoisted(() => vi.fn());
const acquireMicrosoftAccessToken = vi.hoisted(() => vi.fn());
const microsoftSignIn = vi.hoisted(() => vi.fn());
const completeMicrosoftSignUp = vi.hoisted(() => vi.fn());

vi.mock("../../api/msalClient", () => ({ isMicrosoftSignInConfigured, acquireMicrosoftAccessToken }));
vi.mock("../../api/authApi", () => ({ login: vi.fn(), register: vi.fn(), microsoftSignIn, completeMicrosoftSignUp }));

const POPUP_BLOCKED_MESSAGE = "Your browser blocked the Microsoft sign-in window. Allow pop-ups for this site and try again.";
const MICROSOFT_REFUSED_MESSAGE = "Microsoft sign-in couldn't be verified. Please try again.";
const CHOOSE_USERNAME_PROMPT = "Choose a username to finish signing in with Microsoft.";

function authFor(username: string) {
  return { token: "app-token", refreshToken: "refresh-token", username, permissions: [] };
}

function renderForm() {
  const onAuthenticated = vi.fn();
  const user = userEvent.setup();
  render(<LoginForm onAuthenticated={onAuthenticated} />);
  return { onAuthenticated, user };
}

function microsoftButton() {
  return screen.getByRole("button", { name: "Sign in with Microsoft" });
}

beforeEach(() => {
  isMicrosoftSignInConfigured.mockReset().mockReturnValue(true);
  acquireMicrosoftAccessToken.mockReset().mockResolvedValue("ms-token");
  microsoftSignIn.mockReset();
  completeMicrosoftSignUp.mockReset();
});

describe("LoginForm Microsoft sign-in", () => {
  it("hides the Microsoft button when sign-in isn't configured", () => {
    isMicrosoftSignInConfigured.mockReturnValue(false);

    renderForm();

    expect(screen.queryByRole("button", { name: "Sign in with Microsoft" })).not.toBeInTheDocument();
  });

  it("signs a linked account straight in", async () => {
    microsoftSignIn.mockResolvedValue({ status: "signedIn", auth: authFor("alice") });
    const { onAuthenticated, user } = renderForm();

    await user.click(microsoftButton());

    await waitFor(() => expect(onAuthenticated).toHaveBeenCalledWith("alice"));
    expect(microsoftSignIn).toHaveBeenCalledWith("ms-token");
  });

  it("asks a new account for a username, then completes sign-up", async () => {
    microsoftSignIn.mockResolvedValue({ status: "usernameRequired" });
    completeMicrosoftSignUp.mockResolvedValue(authFor("bob"));
    const { onAuthenticated, user } = renderForm();

    await user.click(microsoftButton());
    await screen.findByText(CHOOSE_USERNAME_PROMPT);
    await user.type(screen.getByLabelText("Username"), "bob");
    await user.click(screen.getByRole("button", { name: "Continue" }));

    await waitFor(() => expect(onAuthenticated).toHaveBeenCalledWith("bob"));
    expect(completeMicrosoftSignUp).toHaveBeenCalledWith("ms-token", "bob", undefined);
  });

  it("tells the user when the browser blocks the popup", async () => {
    acquireMicrosoftAccessToken.mockRejectedValue({ errorCode: "popup_window_error" });
    const { user } = renderForm();

    await user.click(microsoftButton());

    expect(await screen.findByText(POPUP_BLOCKED_MESSAGE)).toBeInTheDocument();
    expect(microsoftSignIn).not.toHaveBeenCalled();
  });

  it("stays quiet and re-enables the button when the popup is closed", async () => {
    acquireMicrosoftAccessToken.mockRejectedValue({ errorCode: "user_cancelled" });
    const { user } = renderForm();

    await user.click(microsoftButton());

    await waitFor(() => expect(microsoftButton()).toBeEnabled());
    expect(acquireMicrosoftAccessToken).toHaveBeenCalled();
    expect(screen.queryByText(/Microsoft sign-in/)).not.toBeInTheDocument();
  });

  it("explains a Microsoft token the API refuses", async () => {
    microsoftSignIn.mockRejectedValue(new ApiError("Request failed with status code 401", 401, undefined));
    const { user } = renderForm();

    await user.click(microsoftButton());

    expect(await screen.findByText(MICROSOFT_REFUSED_MESSAGE)).toBeInTheDocument();
  });

  it("keeps the username step open when the name is taken", async () => {
    microsoftSignIn.mockResolvedValue({ status: "usernameRequired" });
    completeMicrosoftSignUp.mockRejectedValue(new ApiError("That username is already taken.", 409, undefined));
    const { onAuthenticated, user } = renderForm();

    await user.click(microsoftButton());
    await screen.findByText(CHOOSE_USERNAME_PROMPT);
    await user.type(screen.getByLabelText("Username"), "alice");
    await user.click(screen.getByRole("button", { name: "Continue" }));

    expect(await screen.findByText("That username is already taken.")).toBeInTheDocument();
    expect(screen.getByText(CHOOSE_USERNAME_PROMPT)).toBeInTheDocument();
    expect(screen.getByLabelText("Username")).toBeInTheDocument();
    expect(onAuthenticated).not.toHaveBeenCalled();
  });

  it("disables the Microsoft button while signing in", async () => {
    acquireMicrosoftAccessToken.mockReturnValue(new Promise(() => {}));
    const { user } = renderForm();

    await user.click(microsoftButton());

    await waitFor(() => expect(microsoftButton()).toBeDisabled());
  });

  it("still offers an email field when registering", async () => {
    const { user } = renderForm();

    await user.click(screen.getByRole("button", { name: "Register" }));

    expect(screen.getByLabelText("Email (optional)")).toBeInTheDocument();
  });
});
