import { ConfirmDialog } from "@/components/ui";
import type { StructureDisplayInfoDto } from "@/features/map/api/structureDisplayApi";
import { structureImageSrc } from "@/features/map/util/structureImages";

export interface ReplaceStructureDialogProps {
  /** The structure that would be lost. Null closes the dialog. */
  current: StructureDisplayInfoDto | null;
  /** The structure that would take its place. Null closes the dialog. */
  proposed: StructureDisplayInfoDto | null;
  onConfirm: () => void;
  onCancel: () => void;
}

function StructureSummary({ structure }: { structure: StructureDisplayInfoDto }) {
  const imageSrc = structureImageSrc(structure.code);

  return (
    <div className="flex flex-col items-center gap-1">
      {imageSrc ? <img src={imageSrc} alt="" width={40} height={40} /> : null}
      <span className="text-base font-semibold">{structure.name}</span>
    </div>
  );
}

/** Asks before a new structure replaces the one already holding its slot on the tile. Works for any pair of structures. */
export default function ReplaceStructureDialog({ current, proposed, onConfirm, onCancel }: ReplaceStructureDialogProps) {
  return (
    <ConfirmDialog
      open={current != null && proposed != null}
      title="Replace structure"
      message={
        current != null && proposed != null ? (
          <div className="flex flex-col items-center gap-3 text-center">
            <span>Do you want to replace</span>
            <StructureSummary structure={current} />
            <span>with</span>
            <StructureSummary structure={proposed} />
          </div>
        ) : null
      }
      confirmLabel="Replace"
      onConfirm={onConfirm}
      onCancel={onCancel}
    />
  );
}
