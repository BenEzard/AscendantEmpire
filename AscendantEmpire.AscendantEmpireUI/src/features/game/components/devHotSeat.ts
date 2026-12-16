/**
 * Remove in F-18. Whether the temporary developer hot-seat buttons are offered at all.
 *
 * They call an endpoint that only exists when the API runs in Development, so showing them in a production build would offer two buttons that could do
 * nothing but 404.
 */
export const SHOW_DEV_HOT_SEAT_BUTTONS = import.meta.env.DEV;
