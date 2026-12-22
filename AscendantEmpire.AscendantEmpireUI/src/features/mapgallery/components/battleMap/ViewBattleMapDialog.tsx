import { useState } from "react";
import { Alert, Button, FieldRow, Modal, WholeNumberSlider, errorClass } from "@/components/ui";
import { useNewGameSettingsQuery } from "@/features/matchmaker/hooks/useNewGameSettings";
import { apiErrorMessages } from "@/util/apiErrors";
import { randomSeed, seedError } from "../../tools/battleMapSeed";
import type { BattleMapChoice, BattleMapTile } from "../../types/BattleMapTypes";

export interface ViewBattleMapDialogProps {
  /** The campaign tile to view. The dialog is open while this is set. */
  tile: BattleMapTile | null;
  /** The seed and size to offer, or null for a random seed and the default size. */
  initial: BattleMapChoice | null;
  onCancel: () => void;
  onView: (choice: BattleMapChoice) => void;
}

/** Asks for the seed and size of the Battle Map to look at. */
export default function ViewBattleMapDialog({ tile, ...rest }: ViewBattleMapDialogProps) {
  // Mounted per opening, so each one starts from `initial`.
  return tile == null ? null : <OpenDialog tile={tile} {...rest} />;
}

function OpenDialog({ tile, initial, onCancel, onView }: ViewBattleMapDialogProps & { tile: BattleMapTile }) {
  const [seed, setSeed] = useState(() => initial?.seed ?? randomSeed());
  const [chosenSize, setChosenSize] = useState(initial?.size ?? null);
  const [hasTriedToView, setHasTriedToView] = useState(false);

  const settingsQuery = useNewGameSettingsQuery(true);
  const sizeLimits = settingsQuery.data?.battleMapSettings;
  const size = chosenSize ?? sizeLimits?.defaultBattleMapSize ?? null;

  const shownSeedError = hasTriedToView ? seedError(seed) : null;

  const handleView = () => {
    setHasTriedToView(true);

    if (size != null && seedError(seed) == null) {
      onView({ seed: seed.trim(), size });
    }
  };

  return (
    <Modal
      open
      onClose={onCancel}
      title="View Battle Map"
      footer={
        <>
          <Button variant="secondary" onClick={onCancel}>
            Cancel
          </Button>
          <Button variant="success" onClick={handleView} disabled={sizeLimits == null}>
            View
          </Button>
        </>
      }>
      {settingsQuery.error && (
        <div role="alert" className="mb-3">
          <Alert variant="danger">Battle Map sizes failed: {apiErrorMessages(settingsQuery.error).join(" ")}</Alert>
        </div>
      )}

      <p className="mb-3 text-sm text-slate-700">
        Tile ({tile.x}, {tile.y}): {tile.description}
      </p>

      <FieldRow label="Seed" hint="(The same seed always gives the same Battle Map)" error={shownSeedError ?? undefined}>
        <div className="flex items-center gap-2">
          <input className={errorClass(shownSeedError != null)} value={seed} aria-label="Seed" onChange={(event) => setSeed(event.target.value)} />
          <Button variant="outline-secondary" onClick={() => setSeed(randomSeed())}>
            Random
          </Button>
        </div>
      </FieldRow>

      <FieldRow label="Size" hint="(Width and height of the Battle Map)">
        {sizeLimits == null ? (
          <span className="text-xs text-slate-500">{settingsQuery.isError ? "Unavailable." : "Loading..."}</span>
        ) : (
          <WholeNumberSlider
            value={size}
            min={sizeLimits.minimumBattleMapSize}
            max={sizeLimits.maximumBattleMapSize}
            step={sizeLimits.battleMapSizeIncrement}
            unitLabel="tiles"
            ariaLabel="Size"
            onChange={setChosenSize}
          />
        )}
      </FieldRow>
    </Modal>
  );
}
