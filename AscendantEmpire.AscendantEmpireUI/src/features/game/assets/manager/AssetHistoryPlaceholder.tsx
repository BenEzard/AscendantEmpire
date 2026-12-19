interface AssetHistoryPlaceholderProps {
  /** What the page would be showing, e.g. "production data". */
  subject: string;
  hasSelectedAsset: boolean;
  historyFailed: boolean;
}

/** Stands in for a page's figures while there is no history to draw them from. */
export default function AssetHistoryPlaceholder({ subject, hasSelectedAsset, historyFailed }: AssetHistoryPlaceholderProps) {
  let message = `Loading ${subject}…`;

  if (historyFailed) {
    message = `Could not load ${subject}.`;
  } else if (!hasSelectedAsset) {
    message = `No ${subject} available.`;
  }

  return <p className="text-sm text-slate-500 p-2">{message}</p>;
}
