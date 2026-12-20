const STORAGE_KEY = "ae_notification_panel_pinned";

/** Whether the player asked for the notifications panel to open by itself. Kept per browser, not per account. */
export function loadNotificationPanelPinned(): boolean {
  try {
    return localStorage.getItem(STORAGE_KEY) === "true";
  } catch {
    // A browser that blocks storage throws on access.
    return false;
  }
}

export function saveNotificationPanelPinned(pinned: boolean): void {
  try {
    localStorage.setItem(STORAGE_KEY, String(pinned));
  } catch {
    // Blocked or full storage: the pin still holds until the page is closed.
  }
}
