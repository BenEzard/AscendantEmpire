import { useMemo, useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { HiXMark } from "react-icons/hi2";
import { Alert, Button, Spinner, TabGroup } from "@/components/ui";
import { useMapResourceCatalogueQuery } from "@/features/mapgallery/hooks/useMapResourceCatalogue";
import { useCampaignMapBiomesQuery } from "@/hooks/useCampaignMapBiomes";
import { useCampaignMapGeographiesQuery } from "@/hooks/useCampaignMapGeographies";
import type { Biome } from "@/types/map/Biome";
import type { Geography } from "@/types/map/Geography";
import type { MapResourceType } from "@/types/map/MapResource";
import { apiErrorMessages } from "@/util/apiErrors";
import { getAssetOptions, type AssetOption } from "../../api/assetApi";
import {
  compareFoodSimulation,
  type FoodSimulationComparison,
  type FoodSimulationRequest,
  type FoodSimulatorValues,
} from "../../api/foodSimulatorApi";
import type { CatalogueTechnology } from "../../api/technologyApi";
import { useFoodSimulatorValues } from "../../hooks/useFoodSimulatorValues";
import { useTechnologyCatalogue } from "../../hooks/useTechnologyCatalogue";
import { buildLand, FOUNDING_TILE_INDEX } from "../../tools/foodSimulatorLand";
import { toTrialModifiers, type TrialModifier } from "../../tools/foodSimulatorModifiers";
import { buildTrial, buildTrialSections, type TrialChanges, type TrialFieldNames } from "../../tools/foodSimulatorTrialFields";
import ScenarioPanel, { type ScenarioSettings } from "./ScenarioPanel";
import SimulationResults from "./SimulationResults";
import TechnologySchedulePanel from "./TechnologySchedulePanel";
import TrialValuesPanel from "./TrialValuesPanel";

const DEFAULT_ROUNDS = 30;

/** What High gives, the level the New Game dialog opens on. */
const STARTING_FORAGE_PER_SETTLER = 3;

type TabKey = "scenario" | "trial" | "technology";

/** The Food Resource Simulator: plays one scenario on the game's current values and on a trial's, without saving anything. */
export default function FoodSimulatorViewer({ onClose }: { onClose: () => void }) {
  const valuesQuery = useFoodSimulatorValues();
  const biomesQuery = useCampaignMapBiomesQuery();
  const geographiesQuery = useCampaignMapGeographiesQuery();
  const mapResourcesQuery = useMapResourceCatalogueQuery();
  const technologiesQuery = useTechnologyCatalogue();
  const assetsQuery = useQuery({ queryKey: ["asset-options"], queryFn: ({ signal }) => getAssetOptions(signal) });

  const errors = [valuesQuery, biomesQuery, geographiesQuery, mapResourcesQuery, technologiesQuery, assetsQuery].flatMap((query) =>
    query.error === null ? [] : apiErrorMessages(query.error),
  );

  if (
    valuesQuery.data !== undefined &&
    biomesQuery.data !== undefined &&
    geographiesQuery.data !== undefined &&
    mapResourcesQuery.data !== undefined &&
    technologiesQuery.data !== undefined &&
    assetsQuery.data !== undefined
  ) {
    return (
      <Workspace
        values={valuesQuery.data}
        biomes={biomesQuery.data}
        geographies={geographiesQuery.data}
        mapResourceTypes={mapResourcesQuery.data.flatMap((category) => category.types)}
        technologyCatalogue={technologiesQuery.data}
        assets={assetsQuery.data}
        onClose={onClose}
      />
    );
  }

  return (
    <div className="flex h-full flex-col bg-white text-slate-900">
      <Header onClose={onClose} />
      <div className="flex flex-1 items-center justify-center p-4">
        {errors.length > 0 ? <ErrorList errors={errors} /> : <Spinner />}
      </div>
    </div>
  );
}

interface HeaderProps {
  onClose: () => void;
  onRun?: () => void;
  isRunning?: boolean;
  isOutOfDate?: boolean;
}

function Header({ onClose, onRun, isRunning = false, isOutOfDate = false }: HeaderProps) {
  return (
    <header className="flex shrink-0 items-center gap-3 border-b border-slate-200 bg-stone-100 px-3 py-2">
      <h2 className="text-base font-semibold">Food Resource Simulator</h2>
      <span className="text-sm text-slate-600">Trial values are not saved</span>
      <div className="ml-auto flex items-center gap-2">
        {isOutOfDate && (
          <Alert variant="warning" className="py-1">
            These results are out of date. Press Run to play the scenario again.
          </Alert>
        )}
        {onRun !== undefined && (
          <Button variant="primary" onClick={onRun} disabled={isRunning}>
            {isRunning ? "Running…" : "Run"}
          </Button>
        )}
        <Button variant="outline-secondary" onClick={onClose} aria-label="Close the Food Resource Simulator">
          <HiXMark aria-hidden size={18} />
        </Button>
      </div>
    </header>
  );
}

function ErrorList({ errors }: { errors: string[] }) {
  return (
    <Alert variant="danger">
      {errors.map((error) => (
        <p key={error}>{error}</p>
      ))}
    </Alert>
  );
}

interface WorkspaceProps {
  values: FoodSimulatorValues;
  biomes: Biome[];
  geographies: Geography[];
  mapResourceTypes: MapResourceType[];
  technologyCatalogue: CatalogueTechnology[];
  assets: AssetOption[];
  onClose: () => void;
}

function Workspace({ values, biomes, geographies, mapResourceTypes, technologyCatalogue, assets, onClose }: WorkspaceProps) {
  const paintableBiomes = biomes.filter((biome) => biome.isPaintableOnCampaignMap && biome.isTraversable);

  const [activeTab, setActiveTab] = useState<TabKey>("scenario");
  const [settings, setSettings] = useState<ScenarioSettings>({
    rounds: Math.min(DEFAULT_ROUNDS, values.maxRounds),
    // Zero where the catalogue sets no size, which the simulation refuses until one is entered.
    startingTroops: values.settlerSpawnSize ?? 0,
    startingForage: (values.settlerSpawnSize ?? 0) * STARTING_FORAGE_PER_SETTLER,
    foundOnRound: 1,
    movesUntilFounding: false,
    movementLeftWhenFoundingPercent: 100,
    forceRation: "Full",
    civilianRation: "Full",
    hasGoldenAge: true,
  });
  const [tiles, setTiles] = useState(() => {
    const land = paintableBiomes.filter((biome) => !biome.isWater);

    return buildLand(land.find((biome) => biome.biomeType === "Grassland") ?? land[0], geographies);
  });
  const [technologies, setTechnologies] = useState<FoodSimulationRequest["scenario"]["technologies"]>([]);
  const [changes, setChanges] = useState<TrialChanges>({});
  const [modifiers, setModifiers] = useState<TrialModifier[]>([]);
  const [result, setResult] = useState<{ request: FoodSimulationRequest; values: FoodSimulatorValues; comparison: FoodSimulationComparison } | null>(null);

  const names = useMemo<TrialFieldNames>(
    () => ({
      biome: (biomeType) => biomes.find((biome) => biome.biomeType === biomeType)?.name ?? biomeType,
      mapResource: (id) => mapResourceTypes.find((type) => type.id === id)?.displayName ?? `MapResource ${id}`,
      asset: (id) => assets.find((asset) => asset.id === id)?.displayName ?? `Asset ${id}`,
    }),
    [biomes, mapResourceTypes, assets],
  );

  const sections = buildTrialSections(values, tiles, names);
  const [openSectionKeys, setOpenSectionKeys] = useState(() => sections.filter((section) => section.isOpenAtFirst).map((section) => section.key));

  const request: FoodSimulationRequest = {
    scenario: {
      ...settings,
      foundingTile: tiles[FOUNDING_TILE_INDEX],
      surroundingTiles: tiles.filter((_, index) => index !== FOUNDING_TILE_INDEX),
      technologies,
    },
    trial: { ...buildTrial(sections, changes), ...toTrialModifiers(modifiers) },
  };

  const comparison = useMutation({
    mutationFn: compareFoodSimulation,
    onSuccess: (data, sent) => setResult({ request: sent, values, comparison: data }),
  });

  // React-query keeps the same values object when a refetch finds nothing changed.
  const isOutOfDate = result !== null && (result.values !== values || JSON.stringify(result.request) !== JSON.stringify(request));
  const changeCount = Object.keys(changes).length;

  return (
    <div className="flex h-full flex-col bg-white text-slate-900">
      <Header onClose={onClose} onRun={() => comparison.mutate(request)} isRunning={comparison.isPending} isOutOfDate={isOutOfDate} />

      <div className="flex min-h-0 flex-1">
        <div className="w-[440px] shrink-0 overflow-y-auto border-r border-slate-200 p-3">
          <TabGroup<TabKey>
            label="Simulator inputs"
            activeTab={activeTab}
            onTabChange={setActiveTab}
            tabs={[
              {
                key: "scenario",
                label: "Scenario",
                content: (
                  <ScenarioPanel
                    settings={settings}
                    onSettingsChange={setSettings}
                    values={values}
                    land={{
                      tiles,
                      biomes: paintableBiomes,
                      geographies,
                      mapResourceTypes: values.mapResourceTypes,
                      catalogueTypes: mapResourceTypes,
                      names,
                      onChange: setTiles,
                    }}
                  />
                ),
              },
              {
                key: "trial",
                label: changeCount === 0 ? "Trial values" : `Trial values (${changeCount} changed)`,
                content: (
                  <TrialValuesPanel
                    sections={sections}
                    changes={changes}
                    onChange={setChanges}
                    openSectionKeys={openSectionKeys}
                    onToggleSection={(key) =>
                      setOpenSectionKeys((open) => (open.includes(key) ? open.filter((openKey) => openKey !== key) : [...open, key]))
                    }
                  />
                ),
              },
              {
                key: "technology",
                label: "Technology",
                content: (
                  <TechnologySchedulePanel
                    values={values}
                    names={names}
                    catalogue={technologyCatalogue}
                    technologies={technologies}
                    onTechnologiesChange={setTechnologies}
                    modifiers={modifiers}
                    onModifiersChange={setModifiers}
                  />
                ),
              },
            ]}
          />
        </div>

        <main className="min-w-0 flex-1 space-y-3 overflow-y-auto bg-slate-50 p-3">
          {comparison.isError && <ErrorList errors={apiErrorMessages(comparison.error)} />}
          {result === null ? (
            <p className="text-sm text-slate-600">Press Run to play the scenario on the current values and on the trial&apos;s.</p>
          ) : (
            <SimulationResults comparison={result.comparison} startingTroops={result.request.scenario.startingTroops} />
          )}
        </main>
      </div>
    </div>
  );
}
