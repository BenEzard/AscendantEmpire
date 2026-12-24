import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import GalleryMapsTable from "../GalleryMapsTable";
import type { CampaignMapGalleryIndex } from "@/features/mapgallery/api/mapGalleryApi";

// Purely presentational: props in, onDelete out. The parent owns the API call and the confirmation.

function makeMap(overrides: Partial<CampaignMapGalleryIndex> = {}): CampaignMapGalleryIndex {
  return {
    campaignMapGalleryIndexId: 1,
    mapName: "Test Map",
    description: "A map",
    width: 40,
    height: 30,
    horizontalWrap: false,
    verticalWrap: false,
    ...overrides,
  };
}

function rowFor(mapName: string): HTMLElement {
  return screen.getByRole("row", { name: new RegExp(mapName) });
}

describe("rendering", () => {
  it("shows a map's size as width by height", () => {
    render(<GalleryMapsTable maps={[makeMap({ width: 40, height: 30 })]} loading={false} onDelete={vi.fn()} />);

    expect(within(rowFor("Test Map")).getByText("40 × 30")).toBeInTheDocument();
  });

  it("says there are no maps rather than showing an empty grid", () => {
    render(<GalleryMapsTable maps={[]} loading={false} onDelete={vi.fn()} />);

    expect(screen.getByText("No gallery maps found.")).toBeInTheDocument();
  });

  it("shows a loading state on the first load, when there is nothing yet to display", () => {
    render(<GalleryMapsTable maps={[]} loading onDelete={vi.fn()} />);

    expect(screen.getByText("Loading gallery maps…")).toBeInTheDocument();
  });
});

describe("deleting", () => {
  it("hands the whole map to the caller, which needs its name to say what is about to be destroyed", async () => {
    const user = userEvent.setup();
    const onDelete = vi.fn();
    const map = makeMap({ campaignMapGalleryIndexId: 12, mapName: "Doomed" });

    render(<GalleryMapsTable maps={[map]} loading={false} onDelete={onDelete} />);

    await user.click(within(rowFor("Doomed")).getByRole("button", { name: "Delete" }));

    expect(onDelete).toHaveBeenCalledWith(map);
  });

  it("disables the button on the map being deleted, so the purge cannot be started twice", () => {
    render(
      <GalleryMapsTable
        maps={[makeMap({ campaignMapGalleryIndexId: 12, mapName: "Doomed" }), makeMap({ campaignMapGalleryIndexId: 13, mapName: "Bystander" })]}
        loading={false}
        deletingMapId={12}
        onDelete={vi.fn()}
      />,
    );

    expect(within(rowFor("Doomed")).getByRole("button", { name: "Deleting…" })).toBeDisabled();
    expect(within(rowFor("Bystander")).getByRole("button", { name: "Delete" })).toBeEnabled();
  });
});
