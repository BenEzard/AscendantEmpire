import { CollapsibleSection } from "@/components/ui";

/**
 * The Settlement Manager's Garrison page: the forces on guard in the settlement, then the forces it can train.
 */
export default function GarrisonPage() {
  return (
    <div className="flex h-full flex-col gap-3 overflow-auto">
      <CollapsibleSection title="On Guard">
        <p className="p-4 text-center text-sm text-slate-500">Nothing to show here yet.</p>
      </CollapsibleSection>
      <CollapsibleSection title="Train Forces">
        <p className="p-4 text-center text-sm text-slate-500">Nothing to show here yet.</p>
      </CollapsibleSection>
    </div>
  );
}
