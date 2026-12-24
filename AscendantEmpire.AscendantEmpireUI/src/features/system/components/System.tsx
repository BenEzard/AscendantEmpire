// Developer-only "System" tool (a standalone dev tool like the Map Editor), gated behind login via
// AuthGate since its user-administration endpoints require an authenticated bearer token. Its first
// feature is user administration: a toolbar "Users" button loads every user into a table where each
// account can be inactivated for a reason (Quit/Banned/Deleted) or reactivated. A "Games" button lists
// every game and offers a confirmed, permanent delete of one or of all of them. A "Maps" button does the same
// for gallery maps, one at a time.
import { useCallback, useEffect, useMemo, useRef, useState, type ChangeEvent } from "react";
import { HiUsers, HiRectangleStack, HiMap } from "react-icons/hi2";
import { FaFileExport, FaFileImport } from "react-icons/fa6";

import ToolBar from "@/components/ui/toolbar/Toolbar";
import type { ToolBarGroup } from "@/components/ui/toolbar/Toolbar";
import { Alert, Button, ConfirmDialog, HamburgerMenu, ProgressOperationDialog } from "@/components/ui";
import { hasPermission } from "@/api/authToken";
import { useAccountMenu } from "@/features/auth/hooks/useAccountMenu";

import { getUsers, setUserInactive, setUserPermissions } from "../api/usersApi";
import { getGames } from "../api/gamesApi";
import { getGalleryMaps } from "../api/galleryMapsApi";
import type { CampaignMapGalleryIndex } from "@/features/mapgallery/api/mapGalleryApi";
import { INACTIVATION_REASONS } from "../types/User";
import type { AuthUser, InactiveReasonType } from "../types/User";
import type { GameSummary } from "../types/Game";
import type { PermissionType } from "../types/Permission";
import UsersTable from "./UsersTable";
import GamesTable from "./GamesTable";
import GalleryMapsTable from "./GalleryMapsTable";
import UserPermissionsDialog from "./UserPermissionsDialog";
import ExportSelectionDialog from "./ExportSelectionDialog";
import { useCatalogueExport, type CatalogueExportPhase } from "../hooks/useCatalogueExport";
import { useCatalogueImport, type CatalogueImportPhase } from "../hooks/useCatalogueImport";
import { useGameDelete, type GameDeletePhase } from "../hooks/useGameDelete";
import { useGalleryMapDelete, type GalleryMapDeletePhase } from "../hooks/useGalleryMapDelete";

// Which panel the page is currently showing. Each toolbar group flips to its own view.
type SystemView = "none" | "users" | "games" | "maps";

// Short status labels shown under the progress bar for each phase of the export/import state machines.
const EXPORT_PHASE_LABELS: Record<CatalogueExportPhase["phase"], string> = {
  idle: "",
  starting: "Starting export…",
  polling: "Export in progress…",
  downloading: "Preparing download…",
  done: "",
  error: "",
};

const IMPORT_PHASE_LABELS: Record<CatalogueImportPhase["phase"], string> = {
  idle: "",
  starting: "Starting import…",
  polling: "Import in progress…",
  done: "",
  error: "",
};

const DELETE_PHASE_LABELS: Record<GameDeletePhase["phase"], string> = {
  idle: "",
  starting: "Starting deletion…",
  polling: "Deleting game data…",
  done: "",
  error: "",
};

const MAP_DELETE_PHASE_LABELS: Record<GalleryMapDeletePhase["phase"], string> = {
  idle: "",
  starting: "Starting deletion…",
  polling: "Deleting map data…",
  done: "",
  error: "",
};

/** Maps an export/import phase onto the ProgressOperationDialog status prop. */
function progressStatus(phase: string): "active" | "done" | "error" {
  if (phase === "done") {
    return "done";
  }
  if (phase === "error") {
    return "error";
  }
  return "active";
}

export default function System() {
  // The signed-in username and the Log out item, shared with every other page's hamburger menu.
  const { headerLabel: accountHeader, group: accountGroup } = useAccountMenu();

  const [view, setView] = useState<SystemView>("none");
  const [users, setUsers] = useState<AuthUser[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // --- Permissions dialog state -----------------------------------------------------------------
  // The user whose permissions are being edited (null when the dialog is closed), plus its own error and
  // in-flight flag so a failed save can keep the dialog open with the edit intact.
  const [permissionsUser, setPermissionsUser] = useState<AuthUser | null>(null);
  const [permissionsError, setPermissionsError] = useState<string | null>(null);
  const [savingPermissions, setSavingPermissions] = useState(false);

  // --- Games state ------------------------------------------------------------------------------
  // The games list has its own loading and error state rather than sharing the users one, so switching
  // between the two views never shows one view's error over the other's data.
  const [games, setGames] = useState<GameSummary[]>([]);
  const [gamesLoading, setGamesLoading] = useState(false);
  const [gamesError, setGamesError] = useState<string | null>(null);

  // The game awaiting confirmation of its delete, or null when the confirmation dialog is closed.
  const [gameToDelete, setGameToDelete] = useState<GameSummary | null>(null);
  const [confirmingDeleteAll, setConfirmingDeleteAll] = useState(false);

  // Deleting a game is a background job: the endpoint queues it and this state machine polls it to completion.
  const gameDelete = useGameDelete();

  // --- Gallery maps state -----------------------------------------------------------------------
  const [galleryMaps, setGalleryMaps] = useState<CampaignMapGalleryIndex[]>([]);
  const [mapsLoading, setMapsLoading] = useState(false);
  const [mapsError, setMapsError] = useState<string | null>(null);
  const [mapToDelete, setMapToDelete] = useState<CampaignMapGalleryIndex | null>(null);
  const mapDelete = useGalleryMapDelete();

  // The System panel itself only needs SystemPanel, so a user can be standing here without being allowed to
  // delete anything. Reading the claim once matches how PermissionGate does it — permissions only change on
  // login or a token refresh, both of which reload the page.
  const canDeleteGames = useMemo(() => hasPermission("DeleteGame"), []);

  // --- Files (catalogue export / import) state --------------------------------------------------
  // Controls the ExportSelectionDialog opened by the Files group's "Export" button, plus its error banner.
  const [showExportDialog, setShowExportDialog] = useState(false);
  const [exportError, setExportError] = useState<string | null>(null);

  // The name of the file the user picked to import, shown in the import progress dialog title.
  const [importFileName, setImportFileName] = useState("");

  // Hidden file input clicked by the "Import" button so the developer can pick an exported zip.
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  // Background export/import state machines (initiate → poll → download/done), reusing the generic poller.
  const catalogueExport = useCatalogueExport();
  const catalogueImport = useCatalogueImport();

  // Loads (or reloads) the full user list. Used both when opening the Users view and after every
  // status change so the table reflects the server's truth (timestamps, etc.).
  const loadUsers = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const fetched = await getUsers();
      setUsers(fetched);
    } catch (err) {
      // This dev tool has no toast wiring yet, so log for diagnostics and surface an inline message.
      console.error("Failed to load users.", err);
      setError("Failed to load users. See the console for details.");
    } finally {
      setLoading(false);
    }
  }, []);

  // Fetches the games list into the table. Only the settled request touches state, so an effect can start it; whoever calls this marks
  // the list as loading first.
  const requestGames = useCallback(
    () =>
      getGames().then(
        (fetched) => {
          setGames(fetched);
          setGamesLoading(false);
        },
        (err: unknown) => {
          console.error("Failed to load games.", err);
          setGamesError("Failed to load games. See the console for details.");
          setGamesLoading(false);
        },
      ),
    [],
  );

  // Loads (or reloads) the full games list when opening the Games view.
  const loadGames = useCallback(() => {
    setGamesLoading(true);
    setGamesError(null);
    return requestGames();
  }, [requestGames]);

  const requestGalleryMaps = useCallback(
    () =>
      getGalleryMaps().then(
        (fetched) => {
          setGalleryMaps(fetched);
          setMapsLoading(false);
        },
        (err: unknown) => {
          console.error("Failed to load gallery maps.", err);
          setMapsError("Failed to load gallery maps. See the console for details.");
          setMapsLoading(false);
        },
      ),
    [],
  );

  const handleOpenMaps = useCallback(() => {
    setView("maps");
    setMapsLoading(true);
    setMapsError(null);
    void requestGalleryMaps();
  }, [requestGalleryMaps]);

  // Opens the Users view and kicks off a load.
  const handleOpenUsers = useCallback(() => {
    setView("users");
    loadUsers();
  }, [loadUsers]);

  // Opens the Games view and kicks off a load.
  const handleOpenGames = useCallback(() => {
    setView("games");
    loadGames();
  }, [loadGames]);

  // Refresh the list the moment the purge reports complete, so the row disappears without waiting for the
  // developer to close the progress dialog. The list is marked loading during render, and fetched from the effect.
  const deletePhase = gameDelete.deletePhase.phase;
  const [seenDeletePhase, setSeenDeletePhase] = useState(deletePhase);
  if (deletePhase !== seenDeletePhase) {
    setSeenDeletePhase(deletePhase);
    if (deletePhase === "done") {
      setGamesLoading(true);
      setGamesError(null);
    }
  }

  useEffect(() => {
    if (deletePhase === "done") {
      void requestGames();
    }
  }, [deletePhase, requestGames]);

  // The same refresh for the maps list, so a deleted map's row goes as soon as the purge completes.
  const mapDeletePhase = mapDelete.deletePhase.phase;
  const [seenMapDeletePhase, setSeenMapDeletePhase] = useState(mapDeletePhase);
  if (mapDeletePhase !== seenMapDeletePhase) {
    setSeenMapDeletePhase(mapDeletePhase);
    if (mapDeletePhase === "done") {
      setMapsLoading(true);
      setMapsError(null);
    }
  }

  useEffect(() => {
    if (mapDeletePhase === "done") {
      void requestGalleryMaps();
    }
  }, [mapDeletePhase, requestGalleryMaps]);

  // Applies a new reason to a user. Destructive reasons (Banned/Deleted) confirm first; everything
  // else applies immediately. On success we re-fetch so the table mirrors the server exactly.
  const handleSetReason = async (userId: number, reason: InactiveReasonType) => {
    const option = INACTIVATION_REASONS.find((o) => o.reason === reason);
    if (option?.destructive) {
      const target = users.find((u) => u.id === userId);
      const name = target?.username ?? `user ${userId}`;
      const confirmed = window.confirm(`Set ${name} to "${option.label}"? This is a destructive change.`);
      if (confirmed === false) {
        return;
      }
    }

    setError(null);
    try {
      await setUserInactive(userId, reason);
      await loadUsers();
    } catch (err) {
      console.error("Failed to update user status.", err);
      setError("Failed to update user status. See the console for details.");
    }
  };

  // Confirming the delete closes the dialog and hands the game to the background state machine, which owns
  // everything from here on: the DELETE call, the polling, and the progress dialog.
  const handleConfirmDelete = () => {
    if (gameToDelete == null) {
      return;
    }

    const gameId = gameToDelete.gameId;
    setGameToDelete(null);
    gameDelete.startDelete(gameId);
  };

  const handleConfirmDeleteAll = () => {
    setConfirmingDeleteAll(false);
    gameDelete.startDelete("all");
  };

  const deletingAll = gameDelete.deletePhase.phase !== "idle" && gameDelete.deletePhase.target === "all";

  const handleConfirmMapDelete = () => {
    if (mapToDelete == null) {
      return;
    }

    const mapId = mapToDelete.campaignMapGalleryIndexId;
    setMapToDelete(null);
    mapDelete.startDelete(mapId);
  };

  // Saving permissions re-loads the list so the row's summary reflects what was actually persisted, then
  // closes. On failure the dialog stays open with the message, so the edit isn't lost.
  const handlePermissionsCommit = async (permissions: PermissionType[]) => {
    if (permissionsUser == null) {
      return;
    }

    setPermissionsError(null);
    setSavingPermissions(true);

    try {
      await setUserPermissions(permissionsUser.id, permissions);
      await loadUsers();
      setPermissionsUser(null);
    } catch (err) {
      console.error("Failed to save user permissions.", err);
      setPermissionsError(err instanceof Error ? err.message : "Failed to save permissions.");
    } finally {
      setSavingPermissions(false);
    }
  };

  // Confirming the export dialog closes it and kicks off the background export for the chosen kinds. The
  // checkbox ids map straight onto the API's selection flags.
  const handleExportCommit = (selectedIds: string[]) => {
    setExportError(null);
    setShowExportDialog(false);
    catalogueExport.startExport({
      components: selectedIds.includes("components"),
      templates: selectedIds.includes("templates"),
    });
  };

  // Picking a file starts the background import. The input value is cleared so re-picking the same file
  // still fires onChange.
  const handleImportFileChange = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = "";
    if (!file) {
      return;
    }

    setImportFileName(file.name);
    catalogueImport.startImport(file);
  };

  // A "Users" group, "Games" and "Maps" groups, and a "Files" group for catalogue export/import. Games and Maps
  // are omitted entirely without the DeleteGame permission, since deleting is the only thing those pages do.
  const toolBarGroups = useMemo<ToolBarGroup[]>(
    () => [
      {
        // This page has no menu of its own, so the hamburger exists purely to host the account
        // header and Log out, keeping them where they are on every other page.
        caption: "Menu",
        buttons: [
          {
            key: "system-menu",
            render: () => (
              <HamburgerMenu title="System menu" tooltip="Menu" header={accountHeader} groups={accountGroup ? [accountGroup] : []} />
            ),
          },
        ],
      },
      {
        caption: "Users",
        buttons: [
          {
            key: "users",
            icon: <HiUsers />,
            tooltip: "Manage Users",
            active: view === "users",
            onClick: handleOpenUsers,
          },
        ],
      },
      ...(canDeleteGames
        ? [
            {
              caption: "Games",
              buttons: [
                {
                  key: "games",
                  icon: <HiRectangleStack />,
                  tooltip: "Manage Games",
                  active: view === "games",
                  onClick: handleOpenGames,
                },
              ],
            },
            {
              caption: "Maps",
              buttons: [
                {
                  key: "maps",
                  icon: <HiMap />,
                  tooltip: "Manage Gallery Maps",
                  active: view === "maps",
                  onClick: handleOpenMaps,
                },
              ],
            },
          ]
        : []),
      {
        caption: "Files",
        buttons: [
          {
            key: "export-catalogue",
            icon: <FaFileExport />,
            tooltip: "Export Catalogue",
            // Open the selection dialog; the actual export starts when the user confirms their picks.
            onClick: () => {
              setExportError(null);
              setShowExportDialog(true);
            },
          },
          {
            key: "import-catalogue",
            icon: <FaFileImport />,
            tooltip: "Import Catalogue",
            // Delegate to the hidden file input; the import starts from its onChange handler.
            onClick: () => fileInputRef.current?.click(),
          },
        ],
      },
    ],
    [view, handleOpenUsers, handleOpenGames, handleOpenMaps, canDeleteGames, accountHeader, accountGroup],
  );

  return (
    <div className="flex min-h-screen flex-col bg-slate-900 text-slate-200">
      <ToolBar
        groups={toolBarGroups}
        containerClassName="toolbar flex justify-start border-b border-slate-200 bg-stone-100 sticky top-0 z-10"
      />

      {view === "users" && (
        <div className="flex flex-1 flex-col gap-4 p-6">
          <div className="flex items-center justify-between">
            <h1 className="text-2xl font-semibold">Users</h1>
            <span className="text-sm text-slate-400">{users.length} total</span>
          </div>

          {error != null && <Alert variant="danger">{error}</Alert>}

          <UsersTable
            users={users}
            loading={loading}
            onSetReason={handleSetReason}
            onEditPermissions={(user) => {
              setPermissionsError(null);
              setPermissionsUser(user);
            }}
          />
        </div>
      )}

      {view === "games" && (
        <div className="flex flex-1 flex-col gap-4 p-6">
          <div className="flex items-center justify-between">
            <h1 className="text-2xl font-semibold">Games</h1>
            <div className="flex items-center gap-4">
              <span className="text-sm text-slate-400">{games.length} total</span>
              <Button
                variant="danger"
                className="px-3 py-1 text-sm"
                disabled={games.length === 0 || gameDelete.deletingTarget != null}
                onClick={() => setConfirmingDeleteAll(true)}>
                Delete All
              </Button>
            </div>
          </div>

          {gamesError != null && <Alert variant="danger">{gamesError}</Alert>}

          <GamesTable
            games={games}
            loading={gamesLoading}
            deletingTarget={gameDelete.deletingTarget}
            onDelete={(game) => setGameToDelete(game)}
          />
        </div>
      )}

      {view === "maps" && (
        <div className="flex flex-1 flex-col gap-4 p-6">
          <div className="flex items-center justify-between">
            <h1 className="text-2xl font-semibold">Gallery Maps</h1>
            <span className="text-sm text-slate-400">{galleryMaps.length} total</span>
          </div>

          {mapsError != null && <Alert variant="danger">{mapsError}</Alert>}

          <GalleryMapsTable
            maps={galleryMaps}
            loading={mapsLoading}
            deletingMapId={mapDelete.deletingMapId}
            onDelete={(map) => setMapToDelete(map)}
          />
        </div>
      )}

      {view === "none" && (
        <div className="flex flex-1 flex-col items-center justify-center gap-2">
          <h1 className="text-2xl font-semibold">System</h1>
          <p className="text-sm text-slate-400">Pick a tool from the toolbar to get started.</p>
        </div>
      )}

      {/* Hidden file input backing the Files group's Import button. */}
      <input ref={fileInputRef} type="file" accept=".zip" className="hidden" onChange={handleImportFileChange} />

      <UserPermissionsDialog
        open={permissionsUser != null}
        user={permissionsUser}
        saving={savingPermissions}
        error={permissionsError}
        onCancel={() => {
          setPermissionsUser(null);
          setPermissionsError(null);
        }}
        onCommit={handlePermissionsCommit}
      />

      {/* Deleting a game is irreversible and takes the whole world with it, so it is spelled out before it runs. */}
      <ConfirmDialog
        open={gameToDelete != null}
        title="Delete game"
        confirmLabel="Delete"
        message={
          <>
            <p>
              Permanently delete <strong>{gameToDelete?.gameName}</strong>?
            </p>
            <p className="mt-2">
              Its players, campaign and battle maps, units, orders, structures, battles and turn queues all go with it.
              This cannot be undone.
            </p>
          </>
        }
        onCancel={() => setGameToDelete(null)}
        onConfirm={handleConfirmDelete}
      />

      <ConfirmDialog
        open={confirmingDeleteAll}
        title="Delete all games"
        confirmLabel="Delete All"
        message={
          <>
            <p>
              Permanently delete <strong>all {games.length} games</strong>?
            </p>
            <p className="mt-2">
              Every game's players, campaign and battle maps, units, orders, structures, battles and turn queues all go
              with them. This cannot be undone.
            </p>
          </>
        }
        onCancel={() => setConfirmingDeleteAll(false)}
        onConfirm={handleConfirmDeleteAll}
      />

      {/* Delete progress. Driven by the delete state machine; closing resets it to idle. */}
      <ProgressOperationDialog
        open={gameDelete.isActive}
        title={deletingAll ? "Deleting all games" : "Deleting game"}
        operationLabel={DELETE_PHASE_LABELS[gameDelete.deletePhase.phase]}
        progressPercent={gameDelete.progressPercent}
        status={progressStatus(gameDelete.deletePhase.phase)}
        successMessage={deletingAll ? "Every game and everything in them has been deleted." : "The game and everything in it has been deleted."}
        errorMessage={gameDelete.deletePhase.phase === "error" ? gameDelete.deletePhase.message : undefined}
        onClose={gameDelete.resetDelete}
      />

      <ConfirmDialog
        open={mapToDelete != null}
        title="Delete gallery map"
        confirmLabel="Delete"
        message={
          <>
            <p>
              Permanently delete <strong>{mapToDelete?.mapName}</strong>?
            </p>
            <p className="mt-2">
              Its tiles, MapResource placements, start positions and preview images all go with it. Games already made
              from it are not affected. This cannot be undone.
            </p>
          </>
        }
        onCancel={() => setMapToDelete(null)}
        onConfirm={handleConfirmMapDelete}
      />

      <ProgressOperationDialog
        open={mapDelete.isActive}
        title="Deleting gallery map"
        operationLabel={MAP_DELETE_PHASE_LABELS[mapDelete.deletePhase.phase]}
        progressPercent={mapDelete.progressPercent}
        status={progressStatus(mapDelete.deletePhase.phase)}
        successMessage="The gallery map and everything in it has been deleted."
        errorMessage={mapDelete.deletePhase.phase === "error" ? mapDelete.deletePhase.message : undefined}
        onClose={mapDelete.resetDelete}
      />

      <ExportSelectionDialog
        open={showExportDialog}
        onCancel={() => {
          setShowExportDialog(false);
          setExportError(null);
        }}
        onCommit={handleExportCommit}
        error={exportError}
      />

      {/* Export progress + auto-download. Driven by the export state machine; closing resets it to idle. */}
      <ProgressOperationDialog
        open={catalogueExport.isActive}
        title="Exporting catalogue"
        operationLabel={EXPORT_PHASE_LABELS[catalogueExport.exportPhase.phase]}
        progressPercent={catalogueExport.progressPercent}
        status={progressStatus(catalogueExport.exportPhase.phase)}
        successMessage="Export complete. Your download has started."
        errorMessage={catalogueExport.exportPhase.phase === "error" ? catalogueExport.exportPhase.message : undefined}
        onClose={catalogueExport.resetExport}
      />

      {/* Import progress. Driven by the import state machine; closing resets it to idle. */}
      <ProgressOperationDialog
        open={catalogueImport.isActive}
        title={importFileName ? `Importing "${importFileName}"` : "Importing catalogue"}
        operationLabel={IMPORT_PHASE_LABELS[catalogueImport.importPhase.phase]}
        progressPercent={catalogueImport.progressPercent}
        status={progressStatus(catalogueImport.importPhase.phase)}
        successMessage="Import complete. The catalogue has been updated."
        errorMessage={catalogueImport.importPhase.phase === "error" ? catalogueImport.importPhase.message : undefined}
        onClose={catalogueImport.resetImport}
      />
    </div>
  );
}
