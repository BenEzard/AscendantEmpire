// The Renewable page's two values are one rule read from either end: with 0 Survival Rounds nothing ever goes dormant, so the reseed chance is
// greyed out; with a 0% reseed chance nothing can ever come back, so the Survival Rounds go to 0 with it. A renewable type must carry both
// values whatever they are (the server's pairing rule), so the pair is pinned at 0 rather than cleared.

import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { MapResourceType } from "@/types/map/MapResource";
import { createMapResourceType, withKind } from "../../../tools/mapResourceDraft";
import MapResourceRenewableSection from "../MapResourceRenewableSection";

/** A renewable type carrying both exhaustion values, as withKind gives it on the way in (5 Rounds at 10%). */
function renewableType(): MapResourceType {
  return withKind(createMapResourceType("food", 0), "renewable");
}

describe("Renewable page exhaustion pair", () => {
  it("takes the Survival Rounds to 0 when the Reseed Likelihood is dragged to 0%", () => {
    const onChange = vi.fn();
    render(<MapResourceRenewableSection type={renewableType()} onChange={onChange} />);

    fireEvent.change(screen.getByLabelText("Reseed likelihood"), { target: { value: "0" } });

    expect(onChange).toHaveBeenCalledTimes(1);
    expect(onChange.mock.calls[0][0].reseedLikelihood).toBe(0);
    expect(onChange.mock.calls[0][0].survivalRounds).toBe(0);
  });

  it("leaves the Survival Rounds alone for any other Reseed Likelihood", () => {
    const onChange = vi.fn();
    render(<MapResourceRenewableSection type={{ ...renewableType(), survivalRounds: 7 }} onChange={onChange} />);

    fireEvent.change(screen.getByLabelText("Reseed likelihood"), { target: { value: "25" } });

    expect(onChange.mock.calls[0][0].reseedLikelihood).toBe(0.25);
    expect(onChange.mock.calls[0][0].survivalRounds).toBe(7);
  });

  it("greys the Reseed Likelihood out while the Survival Rounds are 0, since it has nothing to apply to", () => {
    render(<MapResourceRenewableSection type={{ ...renewableType(), survivalRounds: 0 }} onChange={vi.fn()} />);

    expect(screen.getByLabelText("Reseed likelihood")).toBeDisabled();
  });
});
