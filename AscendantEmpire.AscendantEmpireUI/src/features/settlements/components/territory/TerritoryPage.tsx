import { useMemo, useState } from "react";

import { CollapsibleSection } from "@/components/ui";
import { useKnownStructuresQuery } from "@/features/intelligence/hooks/useIntelligenceQueries";
import { usePlayerCampaignMapTilesQuery } from "@/features/map/hooks/useCampaignMapTiles";
import { usePlayerMapResourcesQuery } from "@/features/map/hooks/usePlayerMapResources";
import { useStructureDisplayInfoQuery } from "@/features/map/hooks/useStructureDisplayInfo";
import { useUnitDisplayInfoQuery } from "@/features/map/hooks/useUnitDisplayInfo";
import { useSettlementTerritoryQuery } from "@/features/settlements/hooks/useSettlementTerritory";
import { useCampaignMapBiomesQuery } from "@/hooks/useCampaignMapBiomes";
import { useCampaignMapGeographiesQuery } from "@/hooks/useCampaignMapGeographies";

import TerritoryGrid from "./TerritoryGrid";
import TerritoryResourceTable from "./TerritoryResourceTable";
import { enemyForcesByTileKey } from "./enemyForces";
import { buildResourceTable, tileKeyOf } from "./resourceTableModel";

export interface TerritoryPageProps {
  gameId: number | undefined;
  playerId: number | undefined;
  settlementId: number | null;
  factionColourByPlayerId?: ReadonlyMap<number, string>;
}

/**
 * The Settlement Manager's Territory page: the grid against the page's left edge, and beside it a collapsible Resources section tabling what each territory
 * tile yields.
 *
 * Fetches the territory and everything the grid joins onto it. Hovering a tile in the grid highlights its row in the table.
 */
export default function TerritoryPage({ gameId, playerId, settlementId, factionColourByPlayerId }: TerritoryPageProps) {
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
  const enemyForceByTileKey = useMemo(() => enemyForcesByTileKey(mapTiles?.tiles ?? [], playerId ?? null), [mapTiles, playerId]);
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
          onTileHover={(tile) => setHoveredTileKey(tile == null ? null : tileKeyOf(tile))}
        />
      </div>
      {resourceTable != null ? (
        <CollapsibleSection title="Resources" className="min-w-0 flex-1 overflow-auto">
          <TerritoryResourceTable table={resourceTable} highlightedTileKey={hoveredTileKey} />
        </CollapsibleSection>
      ) : null}
    </div>
  );
}

function PageMessage({ children }: { children: string }) {
  return <div className="flex h-full items-center justify-center text-sm text-slate-400">{children}</div>;
}
