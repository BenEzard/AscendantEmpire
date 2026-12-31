import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, within } from "@testing-library/react";

import type { AssetHistoryLine } from "@/features/game/assets/manager/AssetHistoryChart";
import { getSettlementAssetInputs, type SettlementAssetInput } from "@/features/settlements/api/settlementAssetInputsApi";

import AssetInputsGraph from "../AssetInputsGraph";

interface ChartProps {
  rounds: Record<string, number>[];
  lines: AssetHistoryLine<string>[];
}

const chart = vi.hoisted(() => ({ props: null as unknown }));

vi.mock("@/features/settlements/api/settlementAssetInputsApi", () => ({ getSettlementAssetInputs: vi.fn() }));
// Recharts draws nothing without a real layout, so what it is given is checked instead.
vi.mock("@/features/game/assets/manager/AssetHistoryChart", () => ({
  default: (props: ChartProps) => {
    chart.props = props;
    return null;
  },
}));

const getInputsMock = vi.mocked(getSettlementAssetInputs);
const ROUND_NUMBERS = [6, 7];

function assets(count: number): SettlementAssetInput[] {
  return Array.from({ length: count }, (_, index) => ({
    assetId: index + 1,
    displayName: `Asset ${index + 1}`,
    iconPath: "",
    assetGrade: "None",
    quantities: [100 - index, 200 - index],
  }));
}

async function renderGraph(inputs: SettlementAssetInput[]) {
  getInputsMock.mockResolvedValue({ settlementId: 5, roundNumbers: ROUND_NUMBERS, assets: inputs });

  render(<AssetInputsGraph gameId={1} playerId={2} settlementId={5} />, {
    wrapper: ({ children }) => (
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{children}</QueryClientProvider>
    ),
  });

  return within(await screen.findByRole("list")).getAllByRole("button");
}

function drawn(): ChartProps {
  return chart.props as ChartProps;
}

function drawnKeys(): string[] {
  return drawn().lines.map((line) => line.dataKey);
}

describe("AssetInputsGraph", () => {
  beforeEach(() => {
    getInputsMock.mockReset();
    chart.props = null;
  });

  /** Every asset is offered however many there are, but only the largest few start drawn. */
  it.each([1, 5, 6, 12])("lists all of %i assets and starts with at most five drawn", async (count) => {
    const buttons = await renderGraph(assets(count));

    expect(buttons).toHaveLength(count);
    expect(drawnKeys()).toEqual(["1", "2", "3", "4", "5"].slice(0, count));
  });

  /** The pane reads by name then grade, but which assets start drawn still goes by size, which is the order the API sends. */
  it("lists the assets by name and grade without changing which start drawn", async () => {
    const [first, second, third, fourth, fifth, sixth] = assets(6);
    const buttons = await renderGraph([
      { ...first, displayName: "Wood" },
      { ...second, displayName: "Horse", assetGrade: "High" },
      { ...third, displayName: "Horse", assetGrade: "Low" },
      { ...fourth, displayName: "Horse", assetGrade: "Medium" },
      { ...fifth, displayName: "Stone" },
      { ...sixth, displayName: "Bone" },
    ]);

    const names = buttons.map((button) => button.textContent);

    expect(names).toEqual(["Bone", "Horse (Low)", "Horse (Medium)", "Horse (High)", "Stone", "Wood"]);
    expect(drawnKeys()).toEqual(["1", "2", "3", "4", "5"]);
  });

  /** Whether an asset starts on or off, switching it moves its own line only, and switching it back restores the graph. */
  it.each([0, 1, 2, 3, 4, 5, 6])("switches only the line of the asset clicked, at position %i", async (position) => {
    const buttons = await renderGraph(assets(7));
    const linesBefore = drawn().lines;
    const key = String(position + 1);
    const wasDrawn = drawnKeys().includes(key);

    fireEvent.click(buttons[position]);

    expect(drawnKeys().includes(key)).toBe(!wasDrawn);
    expect(buttons[position]).toHaveAttribute("aria-pressed", String(!wasDrawn));
    // Colours included: the lines left on must not be repainted.
    expect(drawn().lines.filter((line) => line.dataKey !== key)).toEqual(linesBefore.filter((line) => line.dataKey !== key));

    fireEvent.click(buttons[position]);

    expect(drawn().lines).toEqual(linesBefore);
  });

  /** Clears lines on by default and by choice alike, and leaves a clean start for picking a single asset. */
  it.each([0, 6])("switches every line off with Select None, then draws only the asset picked at position %i", async (position) => {
    const buttons = await renderGraph(assets(7));
    const selectNone = screen.getByRole("button", { name: "Select None" });
    fireEvent.click(buttons[5]);

    fireEvent.click(selectNone);

    expect(drawnKeys()).toEqual([]);
    expect(selectNone).toBeDisabled();

    fireEvent.click(buttons[position]);

    expect(drawnKeys()).toEqual([String(position + 1)]);
    expect(selectNone).toBeEnabled();
  });

  /** With every line on, no two may look alike, even once the colours have run out. */
  it("gives every asset its own colour and dash pattern", async () => {
    const buttons = await renderGraph(assets(24));
    buttons.filter((button) => button.getAttribute("aria-pressed") === "false").forEach((button) => fireEvent.click(button));

    const styles = drawn().lines.map((line) => `${line.colour} ${line.dashes}`);

    expect(styles).toHaveLength(24);
    expect(new Set(styles).size).toBe(24);
  });

  /** The API sends one list per asset, and the chart needs one row per round. */
  it("lines each asset's figures up with their rounds", async () => {
    const inputs = assets(3);
    await renderGraph(inputs);

    ROUND_NUMBERS.forEach((roundNumber, index) => {
      const row = drawn().rounds[index];

      expect(row.roundNumber).toBe(roundNumber);
      inputs.forEach((asset) => expect(row[String(asset.assetId)]).toBe(asset.quantities[index]));
    });
  });

  it("says so when the inputs could not be loaded", async () => {
    getInputsMock.mockRejectedValue(new Error("boom"));

    render(<AssetInputsGraph gameId={1} playerId={2} settlementId={5} />, {
      wrapper: ({ children }) => (
        <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{children}</QueryClientProvider>
      ),
    });

    expect(await screen.findByText("The settlement's inputs could not be loaded.")).toBeInTheDocument();
  });
});
