import {
  GRANT_BADGE_CORNER_RADIUS,
  GRANT_BADGE_KINDS,
  GRANT_BADGE_LETTER_CLASS,
  grantBadgeFontSize,
  type GrantBadgeKind,
} from "@/util/technologyGrantBadges";

export interface GrantBadgeSquareProps {
  kind: GrantBadgeKind;
  /** The square's edge in pixels. The tree draws at GRANT_BADGE_SIZE; a research card draws larger. */
  size: number;
  /** The grant in words, as the square's accessible name, or null where something beside it already says this. */
  label: string | null;
  className?: string;
}

/**
 * One grant, as a tinted square with a letter.
 *
 * Wrapped in its own inline svg rather than drawn as a div, which is what lets the kinds table's fill and stroke classes work unchanged in HTML as well as
 * on the tree canvas. The viewport is two pixels wider than the square so the one-pixel stroke is not clipped.
 *
 * Carries its label as an accessible name rather than being hidden: the app's Tooltip opens on pointer enter alone, with no focus handler and no
 * aria-describedby, so a hover bubble is the whole of what a mouse gets and nothing of what anyone else does. Not focusable and not pressable - a grant is
 * something a technology gives, not something a player acts on. A null label hides it instead, for a key that puts the same words in visible text beside it.
 *
 * The letter comes from the kinds table and is where a per-kind icon will go.
 */
export default function GrantBadgeSquare({ kind, size, label, className }: GrantBadgeSquareProps) {
  const styling = GRANT_BADGE_KINDS[kind];
  const extent = size + 2;
  const centre = extent / 2;

  return (
    <svg
      width={extent}
      height={extent}
      role={label === null ? undefined : "img"}
      aria-label={label ?? undefined}
      aria-hidden={label === null ? true : undefined}
      className={["shrink-0", className].filter(Boolean).join(" ")}
      data-grant-kind={kind}>
      <rect x={1} y={1} width={size} height={size} rx={GRANT_BADGE_CORNER_RADIUS} strokeWidth={1} className={styling.rectClass} />

      {/* Inline rather than a Tailwind size class: Tailwind v4 emits a utility only for a literal class string, so a computed one renders at the browser
          default with nothing failing. */}
      <text
        x={centre}
        y={centre}
        textAnchor="middle"
        dominantBaseline="central"
        style={{ fontSize: grantBadgeFontSize(size) }}
        className={`${GRANT_BADGE_LETTER_CLASS} ${styling.textClass}`}>
        {styling.letter}
      </text>
    </svg>
  );
}
