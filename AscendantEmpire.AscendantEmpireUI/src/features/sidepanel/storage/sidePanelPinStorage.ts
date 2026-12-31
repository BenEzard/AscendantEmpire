/** Keeps its original name, so a pin saved when the panel only held notifications still counts. */
const STORAGE_KEY = "ae_notification_panel_pinned";

/** Whether the player asked for the side panel to open by itself. Kept per browser, not per account. */
export function loadSidePanelPinned(): boolean {
  try {
    return localStorage.getItem(STORAGE_KEY) === "true";
  } catch {
    // A browser that blocks storage throws on access.
    return false;
  }
}

export function saveSidePanelPinned(pinned: boolean): void {
  try {
    localStorage.setItem(STORAGE_KEY, String(pinned));
  } catch {
    // Blocked or full storage: the pin still holds until the page is closed.
  }
}
