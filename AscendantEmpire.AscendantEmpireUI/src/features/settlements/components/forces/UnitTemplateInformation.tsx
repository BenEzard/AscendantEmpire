import { HintIcon } from "@/components/ui";
import { DAMAGE_TYPE_BADGES } from "@/features/unitdesign/types/damageTypeBadges";
import { ALL_DAMAGE_TYPES, damageProfileHasPositiveValue, rawToScaled, type DamageProfile } from "@/features/unitdesign/types/UnitComponent";

import type { UnlockedUnitTemplate } from "./unitTemplates";

export interface UnitTemplateInformationProps {
  /** The template to describe. Null until one is selected. */
  template: UnlockedUnitTemplate | null;
}

/** What the player needs to know about one unit template before recruiting it. */
export default function UnitTemplateInformation({ template }: UnitTemplateInformationProps) {
  if (template == null) {
    return <div className="flex h-full items-center justify-center text-center text-sm text-slate-400">Select a unit to see its details.</div>;
  }

  const stats: { label: string; value: string; hint?: string }[] = [
    { label: "Hitpoints", value: template.hitpoints.toLocaleString() },
    {
      label: "Power / Weight",
      value: `${template.power.toLocaleString()} / ${template.weight.toLocaleString()}`,
      hint: "Power = Strength to move and carry equipment\nWeight = Body plus equipment",
    },
    {
      label: "Movement C / B",
      value: `${template.campaignMovement.toLocaleString()} / ${template.battleMovement.toLocaleString()}`,
      hint: "C = Campaign Movement Points\nB = Battle Movement Points",
    },
    { label: "Sight", value: template.sight.toLocaleString(), hint: "How many tiles it can see on the campaign map" },
    {
      label: "Detection / Visibility",
      value: `${template.detection.toLocaleString()} / ${template.visibility.toLocaleString()}`,
      hint: "Detection = How well it spots enemies\nVisibility = How easily enemies spot it",
    },
    { label: "Carrying Capacity", value: template.carryingCapacity.toLocaleString() },
  ];
  const hasBattleStats = damageProfileHasPositiveValue(template.attack) || damageProfileHasPositiveValue(template.resistance);

  return (
    <div className="flex flex-col gap-3">
      <h3 className="text-lg font-semibold text-slate-800">{template.displayName}</h3>
      {template.largeImageSrc != null ? (
        <img src={template.largeImageSrc} alt="" aria-hidden className="max-h-[120px] max-w-full self-center object-contain" />
      ) : null}
      {template.description != null ? <p className="text-sm text-slate-600">{template.description}</p> : null}
      <dl className="text-sm">
        {stats.map((stat) => (
          <div key={stat.label} className="flex justify-between gap-2 border-t border-slate-200 py-1">
            <dt className="flex items-center gap-1 text-slate-600">
              <span>{stat.label}</span>
              <HintIcon hint={stat.hint} />
            </dt>
            <dd className="font-medium text-slate-900">{stat.value}</dd>
          </div>
        ))}
      </dl>
      {hasBattleStats ? <DamageTable attack={template.attack} resistance={template.resistance} /> : null}
    </div>
  );
}

/** What the unit deals and withstands of each damage type, leaving out those it does neither with. One row per type, as the panel is too narrow for the unit designer's five columns. */
function DamageTable({ attack, resistance }: { attack: DamageProfile; resistance: DamageProfile }) {
  return (
    <table className="w-full text-sm">
      <thead>
        <tr className="text-slate-600">
          <th scope="col" className="py-1 text-left font-medium">Damage Type</th>
          <th scope="col" className="py-1 text-right font-medium">Attack</th>
          <th scope="col" className="py-1 text-right font-medium">Defence</th>
        </tr>
      </thead>
      <tbody>
        {ALL_DAMAGE_TYPES.filter((damageType) => attack[damageType] !== 0 || resistance[damageType] !== 0).map((damageType) => {
          const { title, Icon } = DAMAGE_TYPE_BADGES[damageType];

          return (
            <tr key={damageType} className="border-t border-slate-200">
              <th scope="row" className="py-1 text-left font-normal text-slate-600">
                <span className="flex items-center gap-1">
                  <Icon aria-hidden className="h-4 w-4" />
                  {title}
                </span>
              </th>
              <td className="py-1 text-right font-medium text-slate-900">{rawToScaled(attack[damageType]).toLocaleString()}</td>
              <td className="py-1 text-right font-medium text-slate-900">{rawToScaled(resistance[damageType]).toLocaleString()}</td>
            </tr>
          );
        })}
      </tbody>
    </table>
  );
}
