import { useMemo, useState } from "react";

import { CollapsibleSection } from "@/components/ui";
import { useKnownStructuresQuery } from "@/features/intelligence/hooks/useIntelligenceQueries";
import { usePlayerCampaignMapTilesQuery } from "@/features/map/hooks/useCampaignMapTiles";
import { usePlayerMapResourcesQuery } from "@/features/map/hooks/usePlayerMapResources";
import { useStructureDisplayInfoQuery } from "@/features/map/hooks/useStructureDisplayInfo";
import { useUnitDisplayInfoQuery } from "@/features/map/hooks/useUnitDisplayInfo";
import type { TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";
import { useSettlementTerritoryQuery } from "@/features/settlements/hooks/useSettlementTerritory";
import { useCampaignMapBiomesQuery } from "@/hooks/useCampaignMapBiomes";
import { useCampaignMapGeographiesQuery } from "@/hooks/useCampaignMapGeographies";

import TerritoryExpansionTable from "./TerritoryExpansionTable";
import TerritoryGrid from "./TerritoryGrid";
import TerritoryResourceTable from "./TerritoryResourceTable";
import { enemyForcesByTileKey } from "./enemyForces";
import { buildExpansionOrder, togglePick } from "./expansionOrder";
import { buildResourceTable, tileKeyOf } from "./resourceTableModel";

export interface TerritoryPageProps {
  gameId: number | undefined;
  playerId: number | undefined;
  settlementId: number | null;
  factionColourByPlayerId?: ReadonlyMap<number, string>;
  factionNameByPlayerId?: ReadonlyMap<number, string>;
}

type TerritorySection = "resources" | "expansion";

const NO_PICKS: readonly string[] = [];

/**
 * The Settlement Manager's Territory page: the grid against the page's left edge, and beside it the collapsible Resources section tabling what each territory
 * tile yields, with an Expansion Plans section under it.
 *
 * Only one section is open at a time: opening one folds the other away. Resources starts open. Tile tooltips show only beside Resources; with Expansion Plans open
 * the grid instead shows each tile's coordinates and takes clicks to number the settlement's tiles in the order it would expand into them.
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

  // Kept with the settlement they were made for, so showing another settlement starts its order afresh.
  const [expansionPicks, setExpansionPicks] = useState<{ settlementId: number | null; picks: readonly string[] }>({ settlementId, picks: [] });
  const picks = expansionPicks.settlementId === settlementId ? expansionPicks.picks : NO_PICKS;
  const expansionOrder = useMemo(
    () => (territory.data == null ? [] : buildExpansionOrder(territory.data.tiles, picks, new Set(enemyForceByTileKey.keys()))),
    [territory.data, picks, enemyForceByTileKey],
  );
  const numberByTileKey = useMemo(() => new Map(expansionOrder.map((pick) => [pick.tileKey, pick.number])), [expansionOrder]);
  const isExpansionOpen = openSection === "expansion";

  function toggleSection(section: TerritorySection) {
    setOpenSection((open) => (open === section ? null : section));
  }

  function toggleExpansionPick(tile: TerritoryTile) {
    setExpansionPicks({ settlementId, picks: togglePick(picks, tile) });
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
          onTileClick={isExpansionOpen ? toggleExpansionPick : undefined}
          tileNumberByTileKey={isExpansionOpen ? numberByTileKey : undefined}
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
          <TerritoryExpansionTable order={expansionOrder} />
        </CollapsibleSection>
      </div>
    </div>
  );
}

function PageMessage({ children }: { children: string }) {
  return <div className="flex h-full items-center justify-center text-sm text-slate-400">{children}</div>;
}
