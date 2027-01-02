import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { CampaignMapTilesResponse, ObservedForceDto } from "@/features/map/api/playerCampaignMapApi";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import type { MovementMode } from "@/types/map/MovementMode";
import { readMovementModes } from "../../../hooks/useMovementMode";
import SelectedForceMovementModePicker from "../SelectedForceMovementModePicker";

const { getMovementModeOptions, setMovementMode } = vi.hoisted(() => ({ getMovementModeOptions: vi.fn(), setMovementMode: vi.fn() }));
vi.mock("../../../api/movementModeApi", () => ({ getMovementModeOptions, setMovementMode }));

const TILES_KEY = playerCampaignTilesKey(1, 2);

/** Opens the picker for forces 7 and 8, on a map that also holds an enemy, whose mode is masked. */
async function openPicker(first: MovementMode, second: MovementMode) {
  const forces = [
    { id: 7, movementMode: first },
    { id: 8, movementMode: second },
    { id: 9, movementMode: null },
  ] as ObservedForceDto[];
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  queryClient.setQueryData(TILES_KEY, { tiles: [{ xCoord: 1, yCoord: 1, forces }] });

  const readModes = () => readMovementModes(queryClient.getQueryData<CampaignMapTilesResponse>(TILES_KEY)?.tiles);
  const onClose = vi.fn();

  render(
    <QueryClientProvider client={queryClient}>
      <SelectedForceMovementModePicker gameId={1} playerId={2} selectedForceIds={[7, 8]} movementModeByForceId={readModes()} onClose={onClose} />
    </QueryClientProvider>,
  );
  await waitFor(() => expect(screen.getByRole("button", { name: /^Normal/ })).toBeEnabled());

  return { readModes, onClose };
}

describe("SelectedForceMovementModePicker", () => {
  beforeEach(() => {
    getMovementModeOptions.mockResolvedValue({ stealthRefusal: null, isStealthDelayed: false });
    setMovementMode.mockReset();
  });

  it.each([
    ["Stealth", "Stealth", 1],
    ["Stealth", "Normal", 0],
  ] as const)("marks a mode only when every selected force is in it (%s and %s)", async (first, second, marked) => {
    await openPicker(first, second);

    expect(screen.queryAllByRole("button", { pressed: true })).toHaveLength(marked);
  });

  it("changes every selected force, shows it on the map at once, and closes", async () => {
    setMovementMode.mockResolvedValue(undefined);
    const { readModes, onClose } = await openPicker("Normal", "Unafraid");

    await userEvent.click(screen.getByRole("button", { name: /^Stealth/ }));

    await waitFor(() => expect(onClose).toHaveBeenCalled());
    expect(setMovementMode.mock.calls[0][0]).toEqual({ unitInstanceIds: [7, 8], movementMode: "Stealth" });
    expect([...readModes()]).toEqual([
      [7, "Stealth"],
      [8, "Stealth"],
    ]);
  });

  it("stays open with the server's reason when the order is refused", async () => {
    setMovementMode.mockRejectedValue(new Error("Not your turn."));
    const { onClose } = await openPicker("Normal", "Normal");

    await userEvent.click(screen.getByRole("button", { name: /^Stealth/ }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Not your turn.");
    expect(onClose).not.toHaveBeenCalled();
  });
});
