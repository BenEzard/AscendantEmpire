import { useState } from "react";
import { Button, FieldRow, inputClass } from "@/components/ui";
import type { Biome, BiomeType } from "@/types/map/Biome";
import type { CampaignMapGeographyType, Geography } from "@/types/map/Geography";
import type { MapResourceType } from "@/types/map/MapResource";
import { RIVER_EDGES, type RiverWidth } from "@/types/map/Rivers";
import type { FoodSimulationPatch, FoodSimulationTile, FoodSimulatorMapResourceType } from "../../api/foodSimulatorApi";
import { buildPatch, changeTerrain, findHabitat, FOUNDING_TILE_INDEX, geographiesFor, LAND_SIZE, setRiver } from "../../tools/foodSimulatorLand";
import type { TrialFieldNames } from "../../tools/foodSimulatorTrialFields";
import NumberBox from "./NumberBox";

const RIVER_WIDTHS: RiverWidth[] = ["None", "Medium", "Large"];

const RIVER_BORDERS: Record<RiverWidth, string> = { None: "1px solid #cbd5e1", Medium: "3px solid #0284c7", Large: "6px solid #0284c7" };

export interface LandEditorProps {
  tiles: FoodSimulationTile[];
  biomes: Biome[];
  geographies: Geography[];
  mapResourceTypes: FoodSimulatorMapResourceType[];
  catalogueTypes: MapResourceType[];
  names: TrialFieldNames;
  onChange: (tiles: FoodSimulationTile[]) => void;
}

function describeTile(index: number): string {
  return index === FOUNDING_TILE_INDEX ? "Founding tile" : `Tile ${Math.floor(index / LAND_SIZE) + 1}-${(index % LAND_SIZE) + 1}`;
}

/** The village's territory: a map of its tiles, and the terrain, rivers and patches of the one selected. */
export default function LandEditor({ tiles, biomes, geographies, mapResourceTypes, catalogueTypes, names, onChange }: LandEditorProps) {
  const [selectedIndex, setSelectedIndex] = useState(FOUNDING_TILE_INDEX);

  const biomesByType = new Map(biomes.map((biome) => [biome.biomeType, biome]));
  const typesById = new Map(mapResourceTypes.map((type) => [type.id, type]));
  const landBiomes = biomes.filter((biome) => !biome.isWater);

  // A village can only be founded on land the Settler can stand on.
  const geographiesAt = (index: number) => (index === FOUNDING_TILE_INDEX ? geographies.filter((geography) => geography.isTraversable) : geographies);

  const tile = tiles[selectedIndex];
  const tileBiome = biomesByType.get(tile.biome);
  const tileGeographies = tileBiome === undefined ? [] : geographiesFor(tileBiome, geographiesAt(selectedIndex));
  const addableTypes = mapResourceTypes.filter(
    (type) => findHabitat(type, tile) !== undefined && !tile.patches.some((patch) => patch.mapResourceTypeId === type.id),
  );

  function withTerrain(index: number, biomeType: BiomeType, geography: CampaignMapGeographyType): FoodSimulationTile {
    const biome = biomesByType.get(biomeType);

    return biome === undefined ? tiles[index] : changeTerrain(tiles[index], biome, geography, geographiesAt(index), typesById);
  }

  function replaceTile(changed: FoodSimulationTile) {
    onChange(tiles.map((existing, index) => (index === selectedIndex ? changed : existing)));
  }

  function fillAll(biomeType: BiomeType) {
    onChange(tiles.map((existing, index) => withTerrain(index, biomeType, existing.geography)));
  }

  function addPatch(typeId: number) {
    const type = typesById.get(typeId);

    if (type !== undefined) {
      const catalogueType = catalogueTypes.find((candidate) => candidate.id === typeId);
      replaceTile({ ...tile, patches: [...tile.patches, buildPatch(type, catalogueType, tile)] });
    }
  }

  function replacePatch(changed: FoodSimulationPatch) {
    replaceTile({ ...tile, patches: tile.patches.map((patch) => (patch.mapResourceTypeId === changed.mapResourceTypeId ? changed : patch)) });
  }

  return (
    <div>
      <FieldRow label="Fill all tiles with">
        <select aria-label="Fill all tiles with" className={inputClass} value="" onChange={(event) => fillAll(event.target.value as BiomeType)}>
          <option value="" disabled>
            Choose a Biome
          </option>
          {landBiomes.map((biome) => (
            <option key={biome.biomeType} value={biome.biomeType}>
              {biome.name}
            </option>
          ))}
        </select>
      </FieldRow>

      <div className="mb-3 grid grid-cols-3 gap-1">
        {tiles.map((mapTile, index) => (
          <button
            key={index}
            type="button"
            aria-label={`${describeTile(index)}: ${names.biome(mapTile.biome)}, ${mapTile.geography}`}
            aria-pressed={index === selectedIndex}
            onClick={() => setSelectedIndex(index)}
            className={`flex h-20 flex-col items-start overflow-hidden p-1.5 text-left text-xs ${
              index === selectedIndex ? "bg-slate-100 outline-2 outline-offset-1 outline-[var(--bs-primary)]" : "bg-white hover:bg-slate-50"
            }`}
            style={{
              borderTop: RIVER_BORDERS[mapTile.rivers.north],
              borderRight: RIVER_BORDERS[mapTile.rivers.east],
              borderBottom: RIVER_BORDERS[mapTile.rivers.south],
              borderLeft: RIVER_BORDERS[mapTile.rivers.west],
            }}>
            <span className="flex items-center gap-1 font-medium text-slate-900">
              <span
                aria-hidden
                className="h-2.5 w-2.5 shrink-0 rounded-sm border border-slate-400"
                style={{ backgroundColor: biomesByType.get(mapTile.biome)?.mapEditorHtmlColor }}
              />
              {names.biome(mapTile.biome)}
            </span>
            <span className="text-slate-600">{mapTile.geography}</span>
            {index === FOUNDING_TILE_INDEX && <span className="font-medium text-slate-700">Village</span>}
            <span className="w-full truncate text-slate-600">{mapTile.patches.map((patch) => names.mapResource(patch.mapResourceTypeId)).join(", ")}</span>
          </button>
        ))}
      </div>

      <h4 className="mb-2 text-sm font-semibold text-slate-800">{describeTile(selectedIndex)}</h4>

      <FieldRow label="Biome">
        <select
          aria-label="Biome"
          className={inputClass}
          value={tile.biome}
          onChange={(event) => replaceTile(withTerrain(selectedIndex, event.target.value as BiomeType, tile.geography))}>
          {(selectedIndex === FOUNDING_TILE_INDEX ? landBiomes : biomes).map((biome) => (
            <option key={biome.biomeType} value={biome.biomeType}>
              {biome.name}
            </option>
          ))}
        </select>
      </FieldRow>

      <FieldRow label="Geography">
        <select
          aria-label="Geography"
          className={inputClass}
          value={tile.geography}
          onChange={(event) => replaceTile(withTerrain(selectedIndex, tile.biome, event.target.value as CampaignMapGeographyType))}>
          {tileGeographies.map((geography) => (
            <option key={geography.campaignMapGeographyType} value={geography.campaignMapGeographyType}>
              {geography.name}
            </option>
          ))}
        </select>
      </FieldRow>

      <FieldRow label="Rivers" align="top">
        <div className="grid grid-cols-2 gap-2">
          {RIVER_EDGES.map((edge) => (
            <label key={edge} className="text-xs text-slate-600 capitalize">
              {edge}
              <select
                aria-label={`River ${edge}`}
                className={inputClass}
                value={tile.rivers[edge]}
                onChange={(event) => onChange(setRiver(tiles, selectedIndex, edge, event.target.value as RiverWidth))}>
                {RIVER_WIDTHS.map((width) => (
                  <option key={width} value={width}>
                    {width}
                  </option>
                ))}
              </select>
            </label>
          ))}
        </div>
      </FieldRow>

      <FieldRow label="Patches" align="top" hint="Only MapResources that can exist on this terrain are offered">
        <div className="space-y-2">
          {tile.patches.map((patch) => {
            const type = typesById.get(patch.mapResourceTypeId);
            const name = names.mapResource(patch.mapResourceTypeId);

            return (
              <div key={patch.mapResourceTypeId} className="rounded border border-slate-200 p-2">
                <div className="mb-1 flex items-center justify-between text-sm">
                  <span>{name}</span>
                  <Button
                    variant="outline-secondary"
                    aria-label={`Remove ${name}`}
                    onClick={() => replaceTile({ ...tile, patches: tile.patches.filter((candidate) => candidate !== patch) })}>
                    Remove
                  </Button>
                </div>
                {type?.isDistribution ? (
                  type.yields.map(({ assetId }) => (
                    <label key={assetId} className="mb-1 block text-xs text-slate-600">
                      {names.asset(assetId)}
                      <NumberBox
                        label={`${name}: ${names.asset(assetId)}`}
                        min={0}
                        value={patch.amounts.find((amount) => amount.assetId === assetId)?.amount ?? 0}
                        onChange={(amount) =>
                          replacePatch({ ...patch, amounts: [...patch.amounts.filter((existing) => existing.assetId !== assetId), { assetId, amount }] })
                        }
                      />
                    </label>
                  ))
                ) : (
                  <label className="block text-xs text-slate-600">
                    Quantity
                    <NumberBox label={`${name}: Quantity`} min={0} value={patch.quantity} onChange={(quantity) => replacePatch({ ...patch, quantity })} />
                  </label>
                )}
              </div>
            );
          })}
          <select
            aria-label="Add a patch"
            className={inputClass}
            value=""
            disabled={addableTypes.length === 0}
            onChange={(event) => addPatch(Number(event.target.value))}>
            <option value="" disabled>
              {addableTypes.length === 0 ? "Nothing else can exist here" : "Add a patch"}
            </option>
            {addableTypes.map((type) => (
              <option key={type.id} value={type.id}>
                {names.mapResource(type.id)}
              </option>
            ))}
          </select>
        </div>
      </FieldRow>
    </div>
  );
}
