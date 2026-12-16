// Loads the full, hydrated unit-design catalogue for the designer: every body + component, each fetched
// in full (the catalogue list rows are lossy — no slots / stats). Bodies are needed as bases and carry the
// slot layout, so we hydrate everything up front.
//
// N+1 requests (one list + one per component) is acceptable for the current dev-scale catalogue; if the
// catalogue grows, add a bulk "full catalogue" endpoint and swap the per-code fetch out here.

import { useEffect, useState } from "react";

import { getComponentList } from "./catalogueApi";
import { getComponent } from "./componentsApi";
import type { UnitComponent } from "../types/UnitComponent";

export interface UnitDesignCatalogueState {
  /** Fully-hydrated components (bodies + non-body components). Empty until the load resolves. */
  catalogue: UnitComponent[];
  loading: boolean;
  /** A user-facing message if the load failed, else null. */
  error: string | null;
}

/**
 * Fetches and hydrates the whole catalogue once on mount (when `enabled`). Pass `enabled: false` to skip
 * the fetch entirely — e.g. when the host injects its own catalogue for tests.
 */
export function useUnitDesignCatalogue(enabled: boolean = true): UnitDesignCatalogueState {
  const [catalogue, setCatalogue] = useState<UnitComponent[]>([]);
  const [loading, setLoading] = useState<boolean>(enabled);
  const [error, setError] = useState<string | null>(null);

  // Becoming enabled starts a load, so the flag is raised in the same render; the state starts out loading for a hook mounted enabled.
  const [seenEnabled, setSeenEnabled] = useState(enabled);
  if (enabled !== seenEnabled) {
    setSeenEnabled(enabled);
    if (enabled) {
      setLoading(true);
      setError(null);
    }
  }

  useEffect(() => {
    if (!enabled) {
      return;
    }

    // Guards against setting state after unmount (the load is a multi-request async chain).
    let cancelled = false;

    (async () => {
      try {
        const rows = await getComponentList();
        // Hydrate each row to a full component; a single failure fails the whole load (reported below).
        const hydrated = await Promise.all(rows.map((row) => getComponent(row.code)));
        if (!cancelled) {
          setCatalogue(hydrated);
        }
      } catch (err) {
        if (!cancelled) {
          setError(err instanceof Error ? err.message : "Failed to load the unit-design catalogue.");
        }
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    })();

    return () => {
      cancelled = true;
    };
  }, [enabled]);

  return { catalogue, loading, error };
}
