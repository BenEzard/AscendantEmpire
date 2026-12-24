// Read-only admin grid of gallery maps for the dev System tool, each row with a Delete button. The markup matches
// GamesTable, since the two views sit one toolbar click apart.

import { Button, Spinner } from "@/components/ui";
import type { CampaignMapGalleryIndex } from "@/features/mapgallery/api/mapGalleryApi";

interface GalleryMapsTableProps {
  maps: CampaignMapGalleryIndex[];
  loading: boolean;
  /** Called when an admin asks to delete a map. Confirmation is the caller's job. */
  onDelete: (map: CampaignMapGalleryIndex) => void;
  /** The map currently being deleted, so its row can show the work in progress. */
  deletingMapId?: number | null;
}

export default function GalleryMapsTable({ maps, loading, onDelete, deletingMapId = null }: GalleryMapsTableProps) {
  if (loading && maps.length === 0) {
    return (
      <div className="flex items-center justify-center gap-2 py-12 text-slate-400">
        <Spinner />
        <span>Loading gallery maps…</span>
      </div>
    );
  }

  if (maps.length === 0) {
    return <p className="py-12 text-center text-sm text-slate-400">No gallery maps found.</p>;
  }

  return (
    <div className="overflow-x-auto rounded-lg border border-slate-700">
      <table className="w-full border-collapse text-sm">
        <thead>
          <tr className="bg-slate-800 text-left text-slate-300">
            <th className="px-3 py-2 font-semibold">ID</th>
            <th className="px-3 py-2 font-semibold">Name</th>
            <th className="px-3 py-2 font-semibold">Description</th>
            <th className="px-3 py-2 font-semibold">Size</th>
            <th className="px-3 py-2 font-semibold">Actions</th>
          </tr>
        </thead>

        <tbody>
          {maps.map((map) => {
            const deleting = deletingMapId === map.campaignMapGalleryIndexId;

            return (
              <tr key={map.campaignMapGalleryIndexId} className="border-t border-slate-700 text-slate-200">
                <td className="px-3 py-2 text-slate-400">{map.campaignMapGalleryIndexId}</td>
                <td className="px-3 py-2 font-medium">{map.mapName}</td>
                <td className="px-3 py-2 text-slate-300">{map.description}</td>
                <td className="px-3 py-2 text-slate-300">
                  {map.width} × {map.height}
                </td>
                <td className="px-3 py-2">
                  <Button variant="danger" className="px-2 py-1 text-xs" disabled={deleting} onClick={() => onDelete(map)}>
                    {deleting ? "Deleting…" : "Delete"}
                  </Button>
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
