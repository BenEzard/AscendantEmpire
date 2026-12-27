import { useMemo } from "react";

import { domainIcons } from "@/components/game/domainIcons";
import { DOMAIN_TYPE_LABELS } from "@/components/game/domainLabels";
import { HintIcon, ToolbarExclusiveButtons, WholeNumberSlider, inputClass, type ToolbarExclusiveItem } from "@/components/ui";
import ComponentCard from "@/features/unitdesign/ComponentCard";
import { DOMAIN_TYPES } from "@/features/unitdesign/types/UnitComponent";

import UnitTemplateInformation from "./UnitTemplateInformation";
import { filterUnitTemplates, type UnitDomainFilter, type UnitTemplateFilter, type UnlockedUnitTemplate } from "./unitTemplates";

export interface RecruitmentOptionsPanelProps {
  /** The unit templates the player has unlocked or designed. */
  templates: readonly UnlockedUnitTemplate[];
  /** Why there are no templates at all, if there are none. */
  templatesMessage: string | null;
  filter: UnitTemplateFilter;
  onFilterChange: (filter: UnitTemplateFilter) => void;
  selectedTemplateId: number | null;
  onSelect: (template: UnlockedUnitTemplate) => void;
  /** The sizes the selected unit may be recruited at, smallest first. Empty while nothing is selected or its organisation is not known. */
  forceSizes: readonly number[];
  /** How many troops the Force will have: one of `forceSizes`, unless that is empty. */
  troops: number;
  onTroopsChange: (troops: number) => void;
  /** Why the selected unit cannot be sized, if it cannot. */
  sizingError: string | null;
  /** Whether the selected unit's sizes are still on their way. */
  isLoadingSizes: boolean;
  /** Why the slider cannot be moved, where nothing is wrong. Shown as a tooltip icon. */
  sizingHint?: string;
}

const DOMAIN_FILTER_ITEMS: ToolbarExclusiveItem[] = [
  { type: "button", key: "All", tooltip: "All domains", icon: <span className="flex h-5 items-center text-sm font-semibold">All</span> },
  ...DOMAIN_TYPES.map((domain): ToolbarExclusiveItem => {
    const Icon = domainIcons[domain];

    return { type: "button", key: domain, tooltip: DOMAIN_TYPE_LABELS[domain], icon: <Icon size={20} aria-hidden /> };
  }),
];

/**
 * Picks the unit template to recruit: a filterable grid of what the player has unlocked, beside it the details of the one selected, and along the bottom how
 * many troops to recruit.
 *
 * Filtering never clears the selection, so its details stay up while the player looks for something to compare.
 */
export default function RecruitmentOptionsPanel({
  templates,
  templatesMessage,
  filter,
  onFilterChange,
  selectedTemplateId,
  onSelect,
  forceSizes,
  troops,
  onTroopsChange,
  sizingError,
  isLoadingSizes,
  sizingHint,
}: RecruitmentOptionsPanelProps) {
  const shownTemplates = useMemo(() => filterUnitTemplates(templates, filter), [templates, filter]);
  const selectedTemplate = templates.find((template) => template.id === selectedTemplateId) ?? null;

  return (
    <div className="flex h-full flex-col">
      <div className="flex min-h-0 flex-1">
        <div className="flex min-w-0 flex-1 flex-col gap-3 pr-3">
          <div className="flex flex-none items-center gap-3">
            <ToolbarExclusiveButtons
              joined
              items={DOMAIN_FILTER_ITEMS}
              value={filter.domain}
              onChange={(next) => onFilterChange({ ...filter, domain: next as UnitDomainFilter })}
            />
            <input
              type="search"
              className={inputClass}
              placeholder="Search units…"
              aria-label="Search units"
              value={filter.searchText}
              onChange={(event) => onFilterChange({ ...filter, searchText: event.target.value })}
            />
          </div>
          <div className="min-h-0 flex-1 overflow-y-auto">
            {shownTemplates.length === 0 ? (
              <p className="p-4 text-center text-sm text-slate-500">{templatesMessage ?? "No units match these filters."}</p>
            ) : (
              <div className="grid gap-2 [grid-template-columns:repeat(auto-fill,minmax(160px,1fr))]">
                {shownTemplates.map((template) => (
                  <ComponentCard
                    key={template.id}
                    name={template.displayName}
                    imageUrl={template.largeImageSrc}
                    selected={template.id === selectedTemplateId}
                    onClick={() => onSelect(template)}
                  />
                ))}
              </div>
            )}
          </div>
        </div>
        <aside className="w-1/5 flex-none overflow-y-auto border-l border-slate-200 pl-3" aria-label="Unit information">
          <UnitTemplateInformation template={selectedTemplate} />
        </aside>
      </div>
      <div className="mt-2 flex flex-none items-center justify-end gap-4 border-t border-slate-200 pt-2">
        {sizingError != null ? <span className="text-sm text-red-700">{sizingError}</span> : null}
        {isLoadingSizes ? <span className="text-sm text-slate-500">Loading your military organisation…</span> : null}
        <HintIcon hint={sizingHint} />
        <div className="w-80">
          {/* Notched by size rather than counted in troops, because a commissioned unit's sizes are not evenly spaced. */}
          <WholeNumberSlider
            ariaLabel="Troops"
            min={0}
            max={Math.max(forceSizes.length - 1, 0)}
            value={Math.max(forceSizes.indexOf(troops), 0)}
            formatValue={(index) => (forceSizes.length === 0 ? "—" : `${forceSizes[index]} troops`)}
            disabled={forceSizes.length < 2}
            onChange={(index) => onTroopsChange(forceSizes[index])}
          />
        </div>
      </div>
    </div>
  );
}
