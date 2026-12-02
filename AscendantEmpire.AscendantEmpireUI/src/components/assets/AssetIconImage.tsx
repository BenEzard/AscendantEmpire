import { useState } from "react";
import { GiCubes } from "react-icons/gi";

/** Matches the size suffix the catalogue's raster icons carry, which is what makes a larger sibling derivable from the seeded path. */
const SMALL_VARIANT_SUFFIX = /_40px\.png$/i;

const LARGE_VARIANT_SUFFIX = "_120px.png";

interface AssetIconImageProps {
  /** Root-relative URL from the catalogue, or "" where the row has no icon. */
  iconPath: string;
  /**
   * Rendered width and height, in px.
   *
   * Omit it inside an asset ticker: `AssetTicker.css` sizes `.asset-ticker__icon img` from the `--rt-size` token, and an inline width or
   * height set here would beat it. Everywhere else — the toolbar button, the Asset Manager header — pass a size, because a bare image has no
   * sizing of its own there.
   *
   * The box is square and the art is not: a `_120px` icon is 120px wide and whatever height it was drawn at, so the image is fitted inside the
   * box rather than stretched to fill it. Callers get a fixed slot that nothing shifts, and the art keeps its proportions within it.
   */
  size?: number;
  /**
   * Draw the `_120px` art in place of the seeded `_40px` path where that file exists. Pass it wherever the icon renders larger than the small
   * art can carry; leave it off in the tickers, which would otherwise pay the larger art's bytes for a 40px slot.
   */
  preferLargeVariant?: boolean;
  /** Accessible name. Empty (the default) marks the image decorative, which is right wherever a label sits beside it. */
  alt?: string;
  className?: string;
}

/**
 * The paths to try for one icon, best first.
 *
 * Availability of the large art is settled by loading it rather than by a manifest: the catalogue has no column for it, and a 404 on the
 * handful of rows whose `_120px` sibling has not been drawn yet is cheaper than generating and shipping an index of the `public/` tree.
 *
 * Only a `_40px.png` path has a derivable sibling. An SVG needs no variant because it is already resolution-independent, and a path that
 * follows neither shape is passed through untouched.
 */
function resolveIconCandidates(iconPath: string, preferLargeVariant: boolean): string[] {
  // Truthiness rather than a comparison with "": an API that predates the field on a given read sends no path at all, and `src={undefined}`
  // renders as an empty box rather than falling back to the glyph.
  if (!iconPath) {
    return [];
  }

  if (!preferLargeVariant) {
    return [iconPath];
  }

  const largePath = iconPath.replace(SMALL_VARIANT_SUFFIX, LARGE_VARIANT_SUFFIX);
  if (largePath === iconPath) {
    return [iconPath];
  }

  return [largePath, iconPath];
}

/**
 * An Asset's or meta-category's catalogue image, falling back to a generic glyph when it has no icon path or the image fails to load.
 *
 * The path is rendered straight into `src` because these are root-relative URLs served from `public/`, seeded as each row's `IconPath` by
 * `AssetSeedData` on the API side — not bundled assets with an import to resolve.
 *
 * Lives under `components/` rather than with the game feature because the Entity Setup Tool's supply set picker draws Assets as tiles too, and a
 * dev tool reaching into a player-facing feature for a presentational primitive is the wrong dependency direction.
 */
export default function AssetIconImage({ iconPath, size, preferLargeVariant = false, alt = "", className }: AssetIconImageProps) {
  // Remembered per path, so a catalogue fix to a broken path shows the new image rather than staying on the fallback.
  const [failedPaths, setFailedPaths] = useState<string[]>([]);

  const candidates = resolveIconCandidates(iconPath, preferLargeVariant);
  const sourcePath = candidates.find((candidate) => !failedPaths.includes(candidate));

  if (sourcePath != null) {
    return (
      <img
        src={sourcePath}
        alt={alt}
        width={size}
        height={size}
        className={className}
        style={size != null ? { width: size, height: size, objectFit: "contain" } : undefined}
        draggable={false}
        onError={() => setFailedPaths((failed) => [...failed, sourcePath])}
      />
    );
  }

  // role/aria-label only when there is a name to carry: an unnamed fallback should stay invisible to assistive technology, the same as alt="".
  return (
    <span
      role={alt === "" ? undefined : "img"}
      aria-label={alt === "" ? undefined : alt}
      aria-hidden={alt === "" ? true : undefined}
      className={className}
      style={size != null ? { width: size, height: size } : undefined}>
      <GiCubes size={size} />
    </span>
  );
}
