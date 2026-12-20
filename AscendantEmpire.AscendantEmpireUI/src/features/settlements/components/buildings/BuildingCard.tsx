export interface BuildingCardProps {
  name: string;
  imagePath: string;
  isSelected: boolean;
  onSelect: () => void;
}

/** One building type in the Buildings page's grid: its image on the left and its name at the top. */
export default function BuildingCard({ name, imagePath, isSelected, onSelect }: BuildingCardProps) {
  return (
    <button
      type="button"
      aria-label={name}
      aria-pressed={isSelected}
      className={[
        "flex h-20 w-full items-start gap-3 rounded-md border p-2 text-left hover:bg-slate-100",
        isSelected ? "border-slate-700 bg-slate-100 ring-1 ring-slate-700" : "border-slate-200 bg-slate-50",
      ].join(" ")}
      onClick={onSelect}>
      <img src={imagePath} alt="" aria-hidden className="h-full w-16 shrink-0 object-contain" draggable={false} />
      <span className="min-w-0 text-sm font-medium text-slate-900">{name}</span>
    </button>
  );
}
