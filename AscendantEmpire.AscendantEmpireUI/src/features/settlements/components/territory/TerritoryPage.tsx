import { useMemo, useState } from "react";

import { CollapsibleSection } from "@/components/ui";
import { useKnownStructuresQuery } from "@/features/intelligence/hooks/useIntelligenceQueries";
import { usePlayerCampaignMapTilesQuery } from "@/features/map/hooks/useCampaignMapTiles";
import { usePlayerMapResourcesQuery } from "@/features/map/hooks/usePlayerMapResources";
import { useStructureDisplayInfoQuery } from "@/features/map/hooks/useStructureDisplayInfo";
import { useUnitDisplayInfoQuery } from "@/features/map/hooks/useUnitDisplayInfo";
import type { ExpansionTileCoord, TileSelection } from "@/features/settlements/api/settlementExpansionOrderApi";
import { useSettlementExpansionOrderQuery, useUpdateSettlementExpansionOrder } from "@/features/settlements/hooks/useSettlementExpansionOrder";
import { useSettlementTerritoryQuery } from "@/features/settlements/hooks/useSettlementTerritory";
import { useCampaignMapBiomesQuery } from "@/hooks/useCampaignMapBiomes";
import { useCampaignMapGeographiesQuery } from "@/hooks/useCampaignMapGeographies";

import TerritoryExpansionTable from "./TerritoryExpansionTable";
import TerritoryGrid from "./TerritoryGrid";
import TerritoryResourceTable from "./TerritoryResourceTable";
import TerritoryTileDetails from "./TerritoryTileDetails";
import { enemyForcesByTileKey } from "./enemyForces";
import { EMPTY_PLAN, buildExpansionOrder, chooseTile, isPickableTile, planOfOrder, planWithinTerritory, selectionOf, type ExpansionPlan } from "./expansionOrder";
import { buildResourceTable, tileKeyOf } from "./resourceTableModel";
import { describeTile } from "./tileDescription";

export interface TerritoryPageProps {
  gameId: number | undefined;
  playerId: number | undefined;
  settlementId: number | null;
  factionColourByPlayerId?: ReadonlyMap<number, string>;
  factionNameByPlayerId?: ReadonlyMap<number, string>;
}

type TerritorySection = "resources" | "expansion";

/**
 * The Settlement Manager's Territory page: the grid against the page's left edge, and beside it the collapsible Resources section tabling what each territory
 * tile yields, with an Expansion Plans section under it.
 *
 * Only one section is open at a time: opening one folds the other away. Resources starts open. Tile tooltips show only beside Resources; with Expansion Plans open
 * the grid instead shows each tile's coordinates and takes clicks to select one of the settlement's tiles, whose details show above the order with the choice of
 * working it, leaving it to the game or never using it. The order is the settlement's, loaded from the server and saved whole on every choice.
 *
 * Fetches the territory and everything the grid joins onto it. Hovering a tile in the grid highlights its row in the table.
 */
export default function TerritoryPage({ gameId, playerId, settlementId, factionColourByPlayerId, factionNameByPlayerId }: TerritoryPageProps) {
  const enabled = gameId != null && playerId != null && settlementId != null;

  const territory = useSettlementTerritoryQuery(gameId, playerId, settlementId, enabled);
  const { data: biomes } = useCampaignMapBiomesQuery();
  const { data: geographies } = useCampaignMapGeographiesQuery();
  const { data: mapResources } = usePlayerMapResourcesQuery(gameId, playerId, enabled);
  const { data: knownStructures } = useKnownStructuresQuery(gameId, playerId, enabled);
  const { data: structureDisplay } = useStructureDisplayInfoQuery(enabled);
  const { data: mapTiles } = usePlayerCampaignMapTilesQuery(gameId, playerId, enabled);
  const { data: unitDisplay } = useUnitDisplayInfoQuery(gameId, enabled);

  const [hoveredTileKey, setHoveredTileKey] = useState<string | null>(null);
  const [openSection, setOpenSection] = useState<TerritorySection | null>("resources");
  const enemyForceByTileKey = useMemo(() => enemyForcesByTileKey(mapTiles?.tiles ?? [], playerId ?? null), [mapTiles, playerId]);

  const savedOrder = useSettlementExpansionOrderQuery(gameId, playerId, settlementId, enabled);
  const saveOrder = useUpdateSettlementExpansionOrder(gameId, playerId, settlementId);
  const savedPlan = useMemo(() => (savedOrder.data == null ? EMPTY_PLAN : planOfOrder(savedOrder.data)), [savedOrder.data]);
  const statusByTileKey = useMemo(() => new Map((savedOrder.data?.tiles ?? []).map((tile) => [tileKeyOf(tile), tile.status])), [savedOrder.data]);

  // A choice shows at once rather than waiting on the save; kept with the settlement it was made for, so another settlement shows its own saved order.
  const [editedPlan, setEditedPlan] = useState<{ settlementId: number | null; plan: ExpansionPlan } | null>(null);
  const plan = editedPlan != null && editedPlan.settlementId === settlementId ? editedPlan.plan : savedPlan;
  const expansionOrder = useMemo(
    () => (territory.data == null ? [] : buildExpansionOrder(territory.data.tiles, plan, new Set(enemyForceByTileKey.keys()), statusByTileKey)),
    [territory.data, plan, enemyForceByTileKey, statusByTileKey],
  );
  const pickByTileKey = useMemo(() => new Map(expansionOrder.map((pick) => [pick.tileKey, pick])), [expansionOrder]);
  const isExpansionOpen = openSection === "expansion";

  const [selectedTileKey, setSelectedTileKey] = useState<string | null>(null);
  const selectedTile = territory.data?.tiles.find((tile) => tileKeyOf(tile) === selectedTileKey && isPickableTile(tile));

  const spareWorkers = savedOrder.data?.spareWorkers ?? 0;
  const isWorkExcluded = expansionOrder.some((pick) => pick.selection === "Excluded" && !pick.isOccupied);

  function toggleSection(section: TerritorySection) {
    setOpenSection((open) => (open === section ? null : section));
  }

  function changeSelection(tileKey: string, selection: TileSelection) {
    // Within the territory as shown, so a tile it has since lost is never sent.
    const shownPlan = planWithinTerritory(plan, territory.data?.tiles ?? []);
    const next = chooseTile(shownPlan, tileKey, selection);

    if (next === shownPlan) {
      return;
    }

    setEditedPlan({ settlementId, plan: next });
    saveOrder.save(
      { tiles: next.player.map(coordOfTileKey), excludedTiles: next.excluded.map(coordOfTileKey) },
      { onSettled: () => setEditedPlan(null) },
    );
  }

  const resourceTable = useMemo(
    () => (territory.data == null ? null : buildResourceTable(territory.data.tiles, mapResources ?? [], new Set(enemyForceByTileKey.keys()))),
    [territory.data, mapResources, enemyForceByTileKey],
  );

  if (!enabled) {
    return <PageMessage>No settlement is selected.</PageMessage>;
  }

  if (territory.isError) {
    return <PageMessage>The settlement's territory could not be loaded.</PageMessage>;
  }

  if (territory.data == null) {
    return <PageMessage>Loading territory…</PageMessage>;
  }

  return (
    <div className="flex h-full items-start justify-start gap-4 overflow-auto">
      <div className="flex h-full shrink-0 items-center">
        <TerritoryGrid
          territory={territory.data}
          biomes={biomes ?? []}
          geographies={geographies ?? []}
          mapResources={mapResources}
          knownStructures={knownStructures}
          structureCodeByStructureId={structureDisplay?.codeByStructureId}
          enemyForceByTileKey={enemyForceByTileKey}
          unitImageSrcByUnitTemplateId={unitDisplay?.imageSrcByUnitTemplateId}
          playerId={playerId ?? null}
          factionColourByPlayerId={factionColourByPlayerId}
          factionNameByPlayerId={factionNameByPlayerId}
          onTileHover={(tile) => setHoveredTileKey(tile == null ? null : tileKeyOf(tile))}
          showTileTooltips={openSection === "resources"}
          onTileClick={isExpansionOpen ? (tile) => setSelectedTileKey(tileKeyOf(tile)) : undefined}
          selectedTileKey={isExpansionOpen ? selectedTileKey : null}
          pickByTileKey={isExpansionOpen ? pickByTileKey : undefined}
          showCoordinates={isExpansionOpen}
        />
      </div>
      <div className="flex min-w-0 flex-1 flex-col overflow-auto [&>section+section]:border-t-0">
        {resourceTable != null ? (
          <CollapsibleSection title="Resources" isOpen={openSection === "resources"} onToggle={() => toggleSection("resources")}>
            <TerritoryResourceTable table={resourceTable} highlightedTileKey={hoveredTileKey} />
          </CollapsibleSection>
        ) : null}
        <CollapsibleSection title="Expansion Plans" isOpen={isExpansionOpen} onToggle={() => toggleSection("expansion")}>
          {selectedTile != null ? (
            <TerritoryTileDetails
              x={selectedTile.x}
              y={selectedTile.y}
              description={describeTile({
                tile: selectedTile,
                biomeName: biomes?.find((biome) => biome.biomeType === selectedTile.biomeType)?.name,
                geographyName: geographies?.find((geography) => geography.campaignMapGeographyType === selectedTile.geographyType)?.name,
                mapResources: (mapResources ?? []).filter((resource) => resource.x === selectedTile.x && resource.y === selectedTile.y),
                isOccupied: selectedTile.isOccupied || enemyForceByTileKey.has(tileKeyOf(selectedTile)),
                hasEnemyForce: enemyForceByTileKey.has(tileKeyOf(selectedTile)),
              })}
              selection={selectionOf(plan, tileKeyOf(selectedTile))}
              onSelectionChange={(selection) => changeSelection(tileKeyOf(selectedTile), selection)}
              disabled={savedOrder.data == null}
            />
          ) : (
            <p className="px-2 pb-2 text-sm text-slate-500">Select a tile to choose whether it is worked.</p>
          )}
          <TerritoryExpansionTable order={expansionOrder} />
          {spareWorkers > 0 && isWorkExcluded ? (
            <p className="px-2 py-1 text-sm text-amber-800">
              Spare workers at the last harvest: {spareWorkers.toLocaleString()}. The only tiles left for them are set to Don't use.
            </p>
          ) : null}
          {saveOrder.isError ? <p className="px-2 py-1 text-sm text-red-700">The expansion order could not be saved.</p> : null}
        </CollapsibleSection>
      </div>
    </div>
  );
}

function coordOfTileKey(tileKey: string): ExpansionTileCoord {
  const [x, y] = tileKey.split(",").map(Number);

  return { x, y };
}

function PageMessage({ children }: { children: string }) {
  return <div className="flex h-full items-center justify-center text-sm text-slate-400">{children}</div>;
}
