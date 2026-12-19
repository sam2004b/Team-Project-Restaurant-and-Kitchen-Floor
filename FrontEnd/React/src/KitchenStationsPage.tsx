import { useCallback, useEffect, useMemo, useState } from "react";
import type { FormEvent } from "react";
import {
  createKitchenStation,
  deactivateKitchenStation,
  getKitchenStations,
  getSelectedRestaurantId,
  renameKitchenStation,
  type KitchenStationResponse,
} from "./services/api";
import { useAuth } from "./services/AuthContext";

type StationDialog =
  | { mode: "save"; station: KitchenStationResponse | null }
  | { mode: "deactivate"; station: KitchenStationResponse };

function getErrorMessage(error: unknown): string {
  return error instanceof Error ? error.message : "An unexpected error occurred.";
}

function validateStationName(value: string): string | null {
  const name = value.trim();
  if (!name) return "Station name is required.";
  if (name.length > 100) return "Station name cannot exceed 100 characters.";
  if ([...name].some((character) => {
    const code = character.charCodeAt(0);
    return code < 32 || (code >= 127 && code <= 159);
  })) {
    return "Station name cannot contain control characters.";
  }
  return null;
}

function KitchenStationsPage() {
  const { account } = useAuth();
  const accountRestaurantId = Number(account?.restaurantId);
  const restaurantId = Number.isSafeInteger(accountRestaurantId) && accountRestaurantId > 0
    ? accountRestaurantId
    : getSelectedRestaurantId();
  const [stations, setStations] = useState<KitchenStationResponse[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState<"all" | "active" | "inactive">("all");
  const [dialog, setDialog] = useState<StationDialog | null>(null);
  const [stationName, setStationName] = useState("");
  const [dialogError, setDialogError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const refreshStations = useCallback(async () => {
    if (!restaurantId) {
      setStations([]);
      setError("No restaurant is selected for this administrator session.");
      setLoading(false);
      return;
    }

    setLoading(true);
    setError(null);
    try {
      setStations(await getKitchenStations(restaurantId));
    } catch (caughtError) {
      setError(getErrorMessage(caughtError));
    } finally {
      setLoading(false);
    }
  }, [restaurantId]);

  useEffect(() => {
    void refreshStations();
  }, [refreshStations]);

  const visibleStations = useMemo(() => {
    const query = search.trim().toLocaleLowerCase();
    return stations.filter((station) => {
      const matchesSearch = !query || station.name.toLocaleLowerCase().includes(query);
      const matchesStatus = statusFilter === "all" ||
        (statusFilter === "active" ? station.isActive : !station.isActive);
      return matchesSearch && matchesStatus;
    });
  }, [search, stations, statusFilter]);

  const activeCount = stations.filter((station) => station.isActive).length;

  const openCreateDialog = () => {
    setStationName("");
    setDialogError(null);
    setDialog({ mode: "save", station: null });
  };

  const openEditDialog = (station: KitchenStationResponse) => {
    setStationName(station.name);
    setDialogError(null);
    setDialog({ mode: "save", station });
  };

  const closeDialog = () => {
    if (saving) return;
    setDialog(null);
    setDialogError(null);
  };

  const saveStation = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!dialog || dialog.mode !== "save" || !restaurantId) return;

    const validationError = validateStationName(stationName);
    if (validationError) {
      setDialogError(validationError);
      return;
    }

    setSaving(true);
    setDialogError(null);
    setNotice(null);
    try {
      const saved = dialog.station
        ? await renameKitchenStation(restaurantId, dialog.station.id, stationName.trim())
        : await createKitchenStation(restaurantId, stationName.trim());
      setStations((current) => [
        ...current.filter((station) => station.id !== saved.id),
        saved,
      ].sort((left, right) => left.name.localeCompare(right.name) || left.id - right.id));
      setNotice(`Station "${saved.name}" ${dialog.station ? "updated" : "created"}.`);
      setDialog(null);
    } catch (caughtError) {
      setDialogError(getErrorMessage(caughtError));
    } finally {
      setSaving(false);
    }
  };

  const confirmDeactivation = async () => {
    if (!dialog || dialog.mode !== "deactivate" || !restaurantId) return;
    const stationToDeactivate = dialog.station;
    setSaving(true);
    setDialogError(null);
    setNotice(null);
    try {
      const updated = await deactivateKitchenStation(restaurantId, stationToDeactivate.id);
      setStations((current) => current.map((station) =>
        station.id === updated.id ? updated : station,
      ));
      setNotice(`Station "${updated.name}" was deactivated.`);
      setDialog(null);
    } catch (caughtError) {
      setDialogError(getErrorMessage(caughtError));
    } finally {
      setSaving(false);
    }
  };

  return (
    <main className="page admin-page kitchen-station-page">
      <header className="admin-header">
        <div>
          <p className="eyebrow">ADMIN / KITCHEN STATIONS</p>
          <h1>Kitchen stations</h1>
          <p className="subtitle">Create and manage the stations used to organize kitchen work.</p>
        </div>
        <button type="button" className="primary-button kitchen-station-add-button" onClick={openCreateDialog} disabled={!restaurantId}>
          + New station
        </button>
      </header>

      <section className="kitchen-station-summary" aria-label="Station summary">
        <article><span>Total stations</span><strong>{stations.length}</strong></article>
        <article><span>Active</span><strong>{activeCount}</strong></article>
        <article><span>Inactive</span><strong>{stations.length - activeCount}</strong></article>
      </section>

      {notice && <p className="kitchen-station-notice" role="status">{notice}</p>}

      <section className="staff-card kitchen-station-list" aria-labelledby="kitchen-station-list-title">
        <div className="staff-card-heading">
          <div>
            <p className="eyebrow">{restaurantId ? `RESTAURANT #${restaurantId}` : "RESTAURANT"}</p>
            <h2 id="kitchen-station-list-title">Station list</h2>
          </div>
          <button type="button" className="secondary-button" onClick={() => void refreshStations()} disabled={loading}>
            {loading ? "Loading..." : "Refresh"}
          </button>
        </div>

        <div className="kitchen-station-filters">
          <label>
            Search stations
            <input
              type="search"
              value={search}
              placeholder="Search by station name"
              onChange={(event) => setSearch(event.target.value)}
            />
          </label>
          <label>
            Status
            <select value={statusFilter} onChange={(event) => {
              const value = event.currentTarget.value;
              setStatusFilter(value === "active" || value === "inactive" ? value : "all");
            }}>
              <option value="all">All stations</option>
              <option value="active">Active</option>
              <option value="inactive">Inactive</option>
            </select>
          </label>
        </div>

        {error ? (
          <div className="kitchen-station-error" role="alert">
            <p>{error}</p>
            <button type="button" onClick={() => void refreshStations()} disabled={loading}>Try again</button>
          </div>
        ) : loading ? (
          <div className="admin-loading" role="status" aria-busy="true">
            <span className="admin-spinner" aria-hidden="true" />
            <span>Loading kitchen stations...</span>
          </div>
        ) : stations.length === 0 ? (
          <div className="admin-empty kitchen-station-empty" role="status">
            <h3>No kitchen stations yet</h3>
            <p>Create a station such as Hot, Cold, Bar, or Dessert to get started.</p>
            <button type="button" className="secondary-button" onClick={openCreateDialog}>Create first station</button>
          </div>
        ) : visibleStations.length === 0 ? (
          <div className="admin-empty kitchen-station-empty" role="status">
            <h3>No matching stations</h3>
            <p>Try a different search or status filter.</p>
          </div>
        ) : (
          <div className="staff-table-wrap">
            <table className="staff-table kitchen-station-table">
              <thead>
                <tr>
                  <th scope="col">Station</th>
                  <th scope="col">Status</th>
                  <th scope="col">Actions</th>
                </tr>
              </thead>
              <tbody>
                {visibleStations.map((station) => (
                  <tr key={station.id}>
                    <td><strong>{station.name}</strong></td>
                    <td>
                      <span className={`staff-status ${station.isActive ? "active" : "revoked"}`}>
                        {station.isActive ? "Active" : "Inactive"}
                      </span>
                    </td>
                    <td>
                      <div className="kitchen-station-actions">
                        <button type="button" className="admin-edit-button" onClick={() => openEditDialog(station)}>
                          Edit
                        </button>
                        {station.isActive && (
                          <button
                            type="button"
                            className="kitchen-station-deactivate"
                            onClick={() => {
                              setDialogError(null);
                              setDialog({ mode: "deactivate", station });
                            }}
                          >
                            Deactivate
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {dialog?.mode === "save" && (
        <div className="admin-modal-backdrop" role="presentation" onMouseDown={(event) => {
          if (event.target === event.currentTarget) closeDialog();
        }}>
          <section className="admin-form-panel kitchen-station-dialog" role="dialog" aria-modal="true" aria-labelledby="station-dialog-title">
            <div className="admin-form-heading">
              <div>
                <p className="eyebrow">KITCHEN CONFIGURATION</p>
                <h2 id="station-dialog-title">{dialog.station ? "Edit station" : "New station"}</h2>
              </div>
              <button type="button" className="admin-close-button" aria-label="Close dialog" onClick={closeDialog} disabled={saving}>×</button>
            </div>
            <form className="admin-dish-form" onSubmit={(event) => void saveStation(event)}>
              <label>
                Station name
                <input
                  type="text"
                  autoFocus
                  autoComplete="off"
                  maxLength={100}
                  required
                  value={stationName}
                  aria-invalid={Boolean(dialogError)}
                  aria-describedby={dialogError ? "station-dialog-error" : undefined}
                  onChange={(event) => {
                    setStationName(event.target.value);
                    setDialogError(null);
                  }}
                  placeholder="e.g. Hot, Cold, Bar"
                />
              </label>
              {dialogError && <p id="station-dialog-error" className="admin-field-error" role="alert">{dialogError}</p>}
              <div className="configuration-dialog-actions">
                <button type="button" className="secondary-button" onClick={closeDialog} disabled={saving}>Cancel</button>
                <button type="submit" className="primary-button" disabled={saving}>
                  {saving ? "Saving..." : dialog.station ? "Save changes" : "Create station"}
                </button>
              </div>
            </form>
          </section>
        </div>
      )}

      {dialog?.mode === "deactivate" && (
        <div className="admin-modal-backdrop" role="presentation" onMouseDown={(event) => {
          if (event.target === event.currentTarget) closeDialog();
        }}>
          <section className="admin-form-panel kitchen-station-dialog" role="dialog" aria-modal="true" aria-labelledby="station-deactivate-title">
            <div className="admin-form-heading">
              <div>
                <p className="eyebrow">KITCHEN CONFIGURATION</p>
                <h2 id="station-deactivate-title">Deactivate {dialog.station.name}?</h2>
              </div>
              <button type="button" className="admin-close-button" aria-label="Close dialog" onClick={closeDialog} disabled={saving}>×</button>
            </div>
            <p className="kitchen-station-confirm-copy">
              This station will remain in the list as inactive. You can rename it later, but it cannot be reactivated from this screen.
            </p>
            {dialogError && <p className="admin-field-error" role="alert">{dialogError}</p>}
            <div className="configuration-dialog-actions">
              <button type="button" className="secondary-button" onClick={closeDialog} disabled={saving}>Cancel</button>
              <button type="button" className="kitchen-station-confirm-deactivate" onClick={() => void confirmDeactivation()} disabled={saving}>
                {saving ? "Deactivating..." : "Deactivate station"}
              </button>
            </div>
          </section>
        </div>
      )}
    </main>
  );
}

export default KitchenStationsPage;
