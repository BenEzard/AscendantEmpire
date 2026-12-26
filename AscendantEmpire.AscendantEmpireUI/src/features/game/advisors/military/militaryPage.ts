/** Height of the dialog's content region, shared so a page can fill it and scroll its own panels. */
export const MILITARY_CONTENT_HEIGHT = "min(620px, calc(100vh - 12rem))";

/**
 * The imperative handle a Military Advisor page exposes to its parent dialog, so the dialog's single footer
 * Save button can save whichever page is currently active.
 */
export interface MilitaryPageHandle {
  /** Persists the page's current edits. Resolves when the save completes (or fails, having surfaced its own error). */
  save: () => Promise<void>;
}
