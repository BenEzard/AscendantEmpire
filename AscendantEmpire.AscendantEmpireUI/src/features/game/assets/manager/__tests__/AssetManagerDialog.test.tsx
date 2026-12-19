import { fireEvent, render, screen, within } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { getPlayerAssetHistory, type PlayerAssetHistory, type PlayerAssetHistoryRound } from "@/features/game/api/playerAssetHistoryApi";
import AssetManagerDialog from "../AssetManagerDialog";
import type { AssetTickerData } from "../../tickers/AssetTickerCollection";

vi.mock("@/features/game/api/playerAssetHistoryApi", () => ({ getPlayerAssetHistory: vi.fn() }));

const getPlayerAssetHistoryMock = vi.mocked(getPlayerAssetHistory);

function aRound(overrides: Partial<PlayerAssetHistoryRound> = {}): PlayerAssetHistoryRound {
  return { roundNumber: 7, produced: 0, lost: 0, added: 0, used: 0, grandTotal: 0, totalWithoutReserves: 0, ...overrides };
}

function aHistory(overrides: Partial<PlayerAssetHistory> = {}): PlayerAssetHistory {
  return { assetId: 1, currentRoundNumber: 7, rounds: [aRound()], settlements: [], ...overrides };
}

function aTicker(overrides: Partial<AssetTickerData> = {}): AssetTickerData {
  return {
    id: 1,
    code: "Wood.GenericLog",
    name: "Generic Log",
    iconPath: "",
    amount: 100,
    amountAddedPerTurn: 0,
    isLuxury: false,
    isImported: false,
    isExported: false,
    hasStrategicReserve: false,
    demandNotMet: false,
    grade: "None",
    ...overrides,
  };
}

const TICKERS = [aTicker(), aTicker({ id: 2, code: "Wood.OakLog", name: "Oak Log" })];

function renderDialog(selectedAssetId: string | null, show = true) {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <AssetManagerDialog
        gameId={1}
        playerId={7}
        show={show}
        tickers={TICKERS}
        selectedAssetId={selectedAssetId}
        onSelectAsset={() => {}}
        onClose={() => {}}
      />
    </QueryClientProvider>,
  );
}

function openPage(name: string) {
  // The button's name starts with its page number.
  fireEvent.click(screen.getByRole("button", { name: new RegExp(`${name}$`) }));
}

describe("AssetManagerDialog", () => {
  beforeEach(() => {
    getPlayerAssetHistoryMock.mockReset();
    getPlayerAssetHistoryMock.mockResolvedValue(aHistory());
  });

  it("asks for the selected asset's history only while it is open", () => {
    renderDialog("Wood.OakLog", false);
    expect(getPlayerAssetHistoryMock).not.toHaveBeenCalled();

    renderDialog("Wood.OakLog");
    expect(getPlayerAssetHistoryMock).toHaveBeenCalledWith(2);
  });

  it("totals every settlement beneath the ten largest", async () => {
    getPlayerAssetHistoryMock.mockResolvedValue(
      aHistory({
        rounds: [aRound({ roundNumber: 6, produced: 650, added: 650 }), aRound({ produced: 660, lost: 12, added: 648 })],
        settlements: [110, 100, 90, 80, 70, 60, 50, 40, 30, 20, 10].map((produced, index) => ({
          settlementId: index + 1,
          name: index === 0 ? null : `Village ${index + 1}`,
          tier: index === 0 ? "Camp" : "Village",
          xCoord: 3,
          yCoord: 4,
          producedThisRound: produced,
          lostThisRound: 0,
          producedLastRound: produced,
        })),
      }),
    );

    renderDialog("Wood.GenericLog");
    openPage("Production");

    expect(await screen.findByRole("cell", { name: "Camp (3, 4)" })).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "Village 10" })).toBeInTheDocument();
    expect(screen.queryByRole("cell", { name: "Village 11" })).not.toBeInTheDocument();

    const footer = screen.getByRole("cell", { name: "All Settlements" }).closest("tr");
    expect(footer).toHaveTextContent("All Settlements66012▲ 10");
  });

  it("opens Production on the top settlements and swaps them for the chart when its tab is chosen", async () => {
    renderDialog("Wood.GenericLog");
    openPage("Production");

    expect(await screen.findByRole("tab", { name: "Top 10", selected: true })).toBeInTheDocument();
    expect(screen.getByRole("table")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("tab", { name: "Production vs Usage" }));
    expect(screen.getByRole("tabpanel", { name: "Production vs Usage" })).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("shows no change in the first recorded round, since last round is unknown rather than zero", async () => {
    getPlayerAssetHistoryMock.mockResolvedValue(aHistory({ rounds: [aRound({ produced: 30, added: 30 })] }));

    renderDialog("Wood.GenericLog");
    openPage("Production");

    await screen.findByRole("cell", { name: "All Settlements" });
    expect(screen.queryByText(/▲/)).not.toBeInTheDocument();
  });

  it("opens Distribution on a blank Allocation tab, with the amount held on Stockpiles after it", async () => {
    renderDialog("Wood.GenericLog");
    openPage("Distribution");

    const tabs = within(screen.getByRole("tablist", { name: "Distribution" })).getAllByRole("tab");
    expect(tabs.map((tab) => tab.textContent)).toEqual(["Allocation", "Stockpiles"]);
    expect(screen.getByRole("tabpanel", { name: "Allocation" })).toBeEmptyDOMElement();

    fireEvent.click(screen.getByRole("tab", { name: "Stockpiles" }));
    expect(await screen.findByRole("heading", { name: "Amount Held" })).toBeInTheDocument();
  });

  it("says so when the history could not be read", async () => {
    getPlayerAssetHistoryMock.mockRejectedValue(new Error("no"));

    renderDialog("Wood.GenericLog");
    openPage("Production");

    expect(await screen.findByText("Could not load production data.")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("tab", { name: "Stockpiles" }));
    expect(screen.getByText("Could not load stockpile data.")).toBeInTheDocument();
  });

  it("shows a real zero on every page rather than a stand-in figure", () => {
    // Every page stays mounted, so one look covers them all.
    renderDialog("Wood.GenericLog");

    expect(screen.queryByText("800")).not.toBeInTheDocument();
  });

  it("offers no placeholder entry once an asset is selected", () => {
    // The dialog is only ever opened by clicking a ticker, so the placeholder is never the live choice and only clutters the dropdown.
    renderDialog("Wood.GenericLog");

    expect(screen.queryByRole("option", { name: "— Select —" })).not.toBeInTheDocument();
    expect(screen.getByRole("combobox")).toHaveValue("Wood.GenericLog");
  });

  it("falls back to a placeholder entry when the selected asset is not in the list", () => {
    // A refetch can withhold the selected asset once nothing is left beneath it, and a select whose value matches no option renders blank.
    renderDialog("Wood.Vanished");

    expect(screen.getByRole("option", { name: "— Select —" })).toBeInTheDocument();
    expect(screen.getByRole("combobox")).toHaveValue("");
  });

  it("lists every ticker it is given, ordered by name", () => {
    renderDialog("Wood.GenericLog");

    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["Generic Log", "Oak Log"]);
  });
});
