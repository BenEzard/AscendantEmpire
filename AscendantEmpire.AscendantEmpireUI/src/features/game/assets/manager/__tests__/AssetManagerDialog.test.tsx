import { render, screen } from "@testing-library/react";
import AssetManagerDialog from "../AssetManagerDialog";
import type { AssetTickerData } from "../../tickers/AssetTickerCollection";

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

function renderDialog(selectedAssetId: string | null) {
  return render(
    <AssetManagerDialog show tickers={TICKERS} selectedAssetId={selectedAssetId} onSelectAsset={() => {}} onClose={() => {}} />,
  );
}

describe("AssetManagerDialog", () => {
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
