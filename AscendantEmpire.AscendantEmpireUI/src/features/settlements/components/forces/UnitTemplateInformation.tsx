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

  const stats = [
    { label: "Service", value: template.service },
    { label: "Hitpoints", value: template.hitpoints.toLocaleString() },
    { label: "Power", value: template.power.toLocaleString() },
    { label: "Movement", value: template.campaignMovement.toLocaleString() },
    { label: "Sight", value: template.sight.toLocaleString() },
    { label: "Carrying Capacity", value: template.carryingCapacity.toLocaleString() },
  ];

  return (
    <div className="flex flex-col gap-3">
      <h3 className="text-lg font-semibold text-slate-800">{template.displayName}</h3>
      {template.imageSrc != null ? <img src={template.imageSrc} alt="" aria-hidden className="h-20 w-20 self-center object-contain" /> : null}
      <p className="text-sm text-slate-600">{template.description}</p>
      <dl className="text-sm">
        {stats.map((stat) => (
          <div key={stat.label} className="flex justify-between gap-2 border-t border-slate-200 py-1">
            <dt className="text-slate-600">{stat.label}</dt>
            <dd className="font-medium text-slate-900">{stat.value}</dd>
          </div>
        ))}
      </dl>
    </div>
  );
}
