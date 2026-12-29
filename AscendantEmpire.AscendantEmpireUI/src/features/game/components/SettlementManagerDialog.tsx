import type { ReactNode } from "react";

import { Button, PagedDialog, dialogTitle } from "@/components/ui";
import BuildingsPage from "@/features/settlements/components/buildings/BuildingsPage";
import ForcesPage from "@/features/settlements/components/forces/ForcesPage";
import PopulationPage from "@/features/settlements/components/population/PopulationPage";
import StockpilePage from "@/features/settlements/components/stockpile/StockpilePage";
import TerritoryPage from "@/features/settlements/components/territory/TerritoryPage";
import { SETTLEMENT_TIER_LABELS, type SettlementTier } from "@/types/map/SettlementTier";

/**
 * The height the content region is pinned to.
 *
 * <remarks>
 * Left as a fixed number rather than sized to the tallest page, so the dialog never resizes as the player pages through it —
 * see `PagedDialogProps.height`. Pages that outgrow it scroll inside it.
 * </remarks>
 */
const CONTENT_HEIGHT_PX = 520;

export interface SettlementManagerDialogProps {
  show: boolean;
  /** The settlement being managed, which is also what identifies it: settlement names are unique in the world. Null while none is open. */
  settlementName: string | null;
  /** The settlement's tier, which titles the dialog. Null while none is open, or when the map read predates it. */
  settlementTier: SettlementTier | null;
  /** The settlement's id, which its pages read it by. Null while none is open. */
  settlementId: number | null;
  gameId: number | undefined;
  playerId: number | undefined;
  /** What the territory boundary and other players' holdings are drawn in. */
  factionColourByPlayerId?: ReadonlyMap<number, string>;
  /** What other players' holdings are called in tile tooltips. */
  factionNameByPlayerId?: ReadonlyMap<number, string>;
  onClose: () => void;
  /** Called once a Unit or Command has been recruited, with a message to tell the player so. */
  onUnitRecruited: (message: string) => void;
}

/** A page with nothing on it yet, so the shell reads as unfinished rather than broken. */
function Placeholder({ children }: { children: ReactNode }) {
  return <div className="flex h-full items-center justify-center text-sm text-slate-400">{children}</div>;
}

/** A page under its heading, styled as the advisor pages head theirs. The body fills what is left, so a page sized to `h-full` still fits. */
function SettlementPage({ heading, children }: { heading: string; children: ReactNode }) {
  return (
    <div className="flex h-full flex-col">
      <h2 className="mb-2 text-xl font-semibold text-slate-800">{heading}</h2>
      <div className="min-h-0 flex-1">{children}</div>
    </div>
  );
}

/** A page's nav icon. Decorative: PagedDialog names the tab from its label. */
function TabIcon({ fileName }: { fileName: string }) {
  return <img src={`/resources/other/${fileName}`} alt="" aria-hidden className="h-6 w-6" />;
}

/**
 * Manages one settlement.
 *
 * <remarks>
 * <para>
 * Opened by double-clicking a Campaign Map tile one of the player's own settlements stands on. The Territory page reads the settlement's tiles and the
 * Buildings page its buildings, the Population page its births and arrivals, and the Stockpile page what its own bank holds; the Forces page recruits Units but
 * lists no defenders yet, and the other pages are placeholders until something reads what they would show.
 * </para>
 * <para>
 * Large and pinned, both deliberately. The panel takes Modal's widest preset, and the content region is fixed at
 * `CONTENT_HEIGHT_PX` so the dialog holds its size from page to page.
 * </para>
 * </remarks>
 */
export default function SettlementManagerDialog({
  show,
  settlementName,
  settlementTier,
  settlementId,
  gameId,
  playerId,
  factionColourByPlayerId,
  factionNameByPlayerId,
  onClose,
  onUnitRecruited,
}: SettlementManagerDialogProps) {
  const titlePrefix = settlementTier == null ? "Settlement Manager" : SETTLEMENT_TIER_LABELS[settlementTier];

  return (
    <PagedDialog
      open={show}
      title={dialogTitle(titlePrefix, settlementName)}
      size="xl"
      height={CONTENT_HEIGHT_PX}
      panelClassName="thick-border-modal"
      onCancel={onClose}
      footer={
        <Button variant="secondary" onClick={onClose}>
          Close
        </Button>
      }
      sections={[
        {
          key: "overview",
          label: "Overview",
          icon: <TabIcon fileName="overview.svg" />,
          content: (
            <SettlementPage heading="Overview">
              <Placeholder>Nothing to show here yet.</Placeholder>
            </SettlementPage>
          ),
        },
        {
          key: "territory",
          label: "Territory",
          icon: <TabIcon fileName="territory.svg" />,
          content: (
            <SettlementPage heading="Territory">
              <TerritoryPage
                gameId={gameId}
                playerId={playerId}
                settlementId={show ? settlementId : null}
                factionColourByPlayerId={factionColourByPlayerId}
                factionNameByPlayerId={factionNameByPlayerId}
              />
            </SettlementPage>
          ),
        },
        {
          key: "forces",
          label: "Forces",
          icon: <TabIcon fileName="bowman.svg" />,
          content: (
            <SettlementPage heading="Forces">
              <ForcesPage gameId={gameId} playerId={playerId} settlementId={show ? settlementId : null} onUnitRecruited={onUnitRecruited} />
            </SettlementPage>
          ),
        },
        {
          key: "population",
          label: "Population",
          icon: <TabIcon fileName="population.svg" />,
          content: (
            <SettlementPage heading="Population">
              <PopulationPage gameId={gameId} playerId={playerId} settlementId={show ? settlementId : null} />
            </SettlementPage>
          ),
        },
        {
          key: "production",
          label: "Production",
          icon: <TabIcon fileName="production.svg" />,
          content: (
            <SettlementPage heading="Production">
              <Placeholder>Nothing to show here yet.</Placeholder>
            </SettlementPage>
          ),
        },
        {
          key: "buildings",
          label: "Buildings",
          icon: <TabIcon fileName="hut.svg" />,
          content: (
            <SettlementPage heading="Buildings">
              <BuildingsPage gameId={gameId} playerId={playerId} settlementId={show ? settlementId : null} />
            </SettlementPage>
          ),
        },
        {
          key: "stockpile",
          label: "Stockpile",
          icon: <TabIcon fileName="barrels.svg" />,
          content: (
            <SettlementPage heading="Stockpile">
              <StockpilePage gameId={gameId} playerId={playerId} settlementId={show ? settlementId : null} />
            </SettlementPage>
          ),
        },
      ]}
    />
  );
}
