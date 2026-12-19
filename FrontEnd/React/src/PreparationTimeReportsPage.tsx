import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Link } from "react-router-dom";
import {
  getDishKitchenStationAssignment,
  getPreparationTimeReport,
} from "./services/api";
import type {
  PreparationTimeReportItem,
  PreparationTimeReportResponse,
} from "./services/api";
import { useAuth } from "./services/AuthContext";
import "./daily-reports.css";
import "./preparation-time-reports.css";

type DishStation = {
  id: number;
  name: string;
};

type PreparationReport = {
  response: PreparationTimeReportResponse;
  stationByDishId: Record<number, DishStation | null>;
};

type ComparisonRow = {
  key: string;
  label: string;
  count: number;
  completed: number;
  averageSeconds: number | null;
};

type ShiftName = "Day" | "Evening" | "Night" | "Unknown";

function localDateInputValue(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function localDateBound(date: string, endOfDay: boolean): string {
  return new Date(`${date}T${endOfDay ? "23:59:59.999" : "00:00:00"}`).toISOString();
}

function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : "Could not load preparation-time data.";
}

function formatDuration(seconds: number | null): string {
  if (seconds == null || !Number.isFinite(seconds) || seconds < 0) return "—";
  const totalSeconds = Math.round(seconds);
  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const remainingSeconds = totalSeconds % 60;
  const parts: string[] = [];
  if (hours > 0) parts.push(`${hours}h`);
  if (minutes > 0) parts.push(`${minutes} min`);
  if (remainingSeconds > 0 || parts.length === 0) parts.push(`${remainingSeconds} sec`);
  return parts.join(" ");
}

function formatLocalTime(item: PreparationTimeReportItem): string {
  const timestamp = item.preparationStartedAtUtc ?? item.createdAtUtc;
  const date = new Date(timestamp);
  return Number.isNaN(date.getTime()) ? "Unavailable" : date.toLocaleString();
}

function shiftForItem(item: PreparationTimeReportItem): ShiftName {
  const timestamp = item.preparationStartedAtUtc ?? item.createdAtUtc;
  const date = new Date(timestamp);
  if (Number.isNaN(date.getTime())) return "Unknown";
  const hour = date.getHours();
  if (hour >= 6 && hour < 14) return "Day";
  if (hour >= 14 && hour < 22) return "Evening";
  return "Night";
}

function validDuration(item: PreparationTimeReportItem): number | null {
  return item.preparationMeasurementStatus === "Completed" &&
    item.preparationDurationSeconds != null &&
    Number.isFinite(item.preparationDurationSeconds) &&
    item.preparationDurationSeconds >= 0
    ? item.preparationDurationSeconds
    : null;
}

function buildComparisons(
  items: PreparationTimeReportItem[],
  groupFor: (item: PreparationTimeReportItem) => { key: string; label: string },
): ComparisonRow[] {
  const groups = new Map<string, {
    label: string;
    count: number;
    durations: number[];
  }>();

  items.forEach((item) => {
    const group = groupFor(item);
    const existing = groups.get(group.key) ?? { label: group.label, count: 0, durations: [] };
    existing.count += 1;
    const duration = validDuration(item);
    if (duration != null) existing.durations.push(duration);
    groups.set(group.key, existing);
  });

  return [...groups.entries()]
    .map(([key, group]) => ({
      key,
      label: group.label,
      count: group.count,
      completed: group.durations.length,
      averageSeconds: group.durations.length > 0
        ? group.durations.reduce((sum, duration) => sum + duration, 0) / group.durations.length
        : null,
    }))
    .sort((first, second) => {
      if (first.averageSeconds == null && second.averageSeconds != null) return 1;
      if (first.averageSeconds != null && second.averageSeconds == null) return -1;
      return (second.averageSeconds ?? 0) - (first.averageSeconds ?? 0) ||
        first.label.localeCompare(second.label);
    });
}

function ComparisonSection({ title, rows }: { title: string; rows: ComparisonRow[] }) {
  const maximumAverage = Math.max(0, ...rows.map((row) => row.averageSeconds ?? 0));

  return (
    <section className="prep-time-comparison" aria-label={`${title} comparison`}>
      <h3>{title}</h3>
      {rows.length === 0 ? (
        <p className="prep-time-no-comparisons">No matching records to compare.</p>
      ) : (
        <div className="prep-time-table-scroll">
          <table>
            <thead>
              <tr>
                <th scope="col">{title}</th>
                <th scope="col">Average</th>
                <th scope="col">Completed / records</th>
                <th scope="col">Relative time</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr key={row.key}>
                  <th scope="row">{row.label}</th>
                  <td>{formatDuration(row.averageSeconds)}</td>
                  <td>{row.completed} / {row.count}</td>
                  <td>
                    <span className="prep-time-bar-track">
                      <span
                        className="prep-time-bar"
                        style={{
                          width: row.averageSeconds == null || maximumAverage === 0
                            ? "0%"
                            : `${(row.averageSeconds / maximumAverage) * 100}%`,
                        }}
                      />
                    </span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}

export default function PreparationTimeReportsPage() {
  const { account } = useAuth();
  const restaurantId = Number(account?.restaurantId);
  const hasRestaurant = Number.isSafeInteger(restaurantId) && restaurantId > 0;
  const today = new Date();
  const [fromDraft, setFromDraft] = useState(() => localDateInputValue(new Date(
    today.getFullYear(),
    today.getMonth(),
    today.getDate() - 6,
  )));
  const [throughDraft, setThroughDraft] = useState(() => localDateInputValue(today));
  const [fromDate, setFromDate] = useState(fromDraft);
  const [throughDate, setThroughDate] = useState(throughDraft);
  const [stationFilter, setStationFilter] = useState("all");
  const [dishFilter, setDishFilter] = useState("all");
  const [shiftFilter, setShiftFilter] = useState("all");
  const [report, setReport] = useState<PreparationReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const requestVersion = useRef(0);

  const loadReport = useCallback(async () => {
    const version = ++requestVersion.current;
    if (!hasRestaurant) {
      setReport(null);
      setLoading(false);
      setError(null);
      return;
    }
    if (!fromDate || !throughDate || throughDate < fromDate) {
      setReport(null);
      setLoading(false);
      setError("The end date must be on or after the start date.");
      return;
    }

    setLoading(true);
    setError(null);
    setReport(null);
    try {
      const response = await getPreparationTimeReport(
        localDateBound(fromDate, false),
        localDateBound(throughDate, true),
      );
      if (response.restaurantId !== restaurantId || !Array.isArray(response.items)) {
        throw new Error("The reporting API returned data for an unexpected restaurant or an invalid response.");
      }

      const dishIds = [...new Set(response.items.map((item) => item.dishId))];
      const assignments = await Promise.all(dishIds.map(async (dishId) => ({
        dishId,
        assignment: await getDishKitchenStationAssignment(restaurantId, dishId),
      })));
      const stationByDishId: Record<number, DishStation | null> = {};
      assignments.forEach(({ dishId, assignment }) => {
        stationByDishId[dishId] = assignment
          ? { id: assignment.kitchenStationId, name: assignment.stationName }
          : null;
      });

      if (version === requestVersion.current) setReport({ response, stationByDishId });
    } catch (caught) {
      if (version === requestVersion.current) setError(errorMessage(caught));
    } finally {
      if (version === requestVersion.current) setLoading(false);
    }
  }, [fromDate, hasRestaurant, restaurantId, throughDate]);

  useEffect(() => {
    void loadReport();
    return () => {
      requestVersion.current += 1;
    };
  }, [loadReport]);

  const allItems = report?.response.items ?? [];
  const stationOptions = useMemo(() => {
    if (!report) return [];
    const stations = new Map<number, string>();
    allItems.forEach((item) => {
      const station = report.stationByDishId[item.dishId];
      if (station) stations.set(station.id, station.name);
    });
    return [...stations.entries()]
      .map(([id, name]) => ({ id, name }))
      .sort((first, second) => first.name.localeCompare(second.name));
  }, [allItems, report]);
  const dishOptions = useMemo(() => [...new Map(allItems.map((item) => [
    item.dishId,
    item.dishName,
  ])).entries()]
    .map(([id, name]) => ({ id, name }))
    .sort((first, second) => first.name.localeCompare(second.name)), [allItems]);
  const shiftOptions = useMemo(() => [...new Set(allItems.map(shiftForItem))]
    .sort((first, second) => first.localeCompare(second)), [allItems]);
  const filteredItems = useMemo(() => allItems.filter((item) => {
    const station = report?.stationByDishId[item.dishId] ?? null;
    return (stationFilter === "all" ||
      (stationFilter === "unassigned" ? station === null : station?.id === Number(stationFilter))) &&
      (dishFilter === "all" || item.dishId === Number(dishFilter)) &&
      (shiftFilter === "all" || shiftForItem(item) === shiftFilter);
  }), [allItems, dishFilter, report, shiftFilter, stationFilter]);

  const comparisons = useMemo(() => {
    const stationRows = buildComparisons(filteredItems, (item) => {
      const station = report?.stationByDishId[item.dishId] ?? null;
      return station
        ? { key: `station-${station.id}`, label: station.name }
        : { key: "station-unassigned", label: "Unassigned" };
    });
    return {
      stationRows,
      dishRows: buildComparisons(filteredItems, (item) => ({
        key: `dish-${item.dishId}`,
        label: item.dishName,
      })),
      shiftRows: buildComparisons(filteredItems, (item) => ({
        key: `shift-${shiftForItem(item)}`,
        label: shiftForItem(item),
      })),
    };
  }, [filteredItems, report]);
  const completedCount = filteredItems.filter((item) => validDuration(item) != null).length;
  const averageSeconds = completedCount > 0
    ? filteredItems.reduce((sum, item) => sum + (validDuration(item) ?? 0), 0) / completedCount
    : null;
  const inProgressCount = filteredItems.filter((item) =>
    item.preparationMeasurementStatus === "InProgress").length;
  const invalidCount = filteredItems.filter((item) =>
    item.preparationMeasurementStatus === "Invalid").length;

  function applyDateRange(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!fromDraft || !throughDraft || throughDraft < fromDraft) {
      setReport(null);
      setError("The end date must be on or after the start date.");
      return;
    }
    setFromDate(fromDraft);
    setThroughDate(throughDraft);
  }

  return (
    <main className="page admin-page staff-page daily-reports-page prep-time-page">
      <header className="admin-header">
        <div>
          <p className="eyebrow">RESTAURANT OPERATIONS / REPORTING</p>
          <h1>Dish preparation time</h1>
          <p className="subtitle">Compare completed preparation durations across kitchen stations, dishes, and shifts.</p>
        </div>
        <div className="prep-time-header-actions">
          <Link className="secondary-button" to="/admin/reports">Sales reports</Link>
          <button
            className="secondary-button"
            type="button"
            disabled={loading || !hasRestaurant}
            onClick={() => void loadReport()}
          >
            {loading ? "Refreshing..." : "Refresh report"}
          </button>
        </div>
      </header>

      {!hasRestaurant && (
        <section className="staff-card" role="status">
          <p>Select a restaurant to review dish preparation times.</p>
          <Link className="secondary-button" to="/admin/staff">Choose a restaurant</Link>
        </section>
      )}

      {hasRestaurant && (
        <>
          <form className="daily-report-date-filter prep-time-date-filter" onSubmit={applyDateRange}>
            <label htmlFor="prep-time-from">From</label>
            <input
              id="prep-time-from"
              type="date"
              value={fromDraft}
              max={throughDraft || undefined}
              onChange={(event) => setFromDraft(event.target.value)}
              required
            />
            <label htmlFor="prep-time-through">Through</label>
            <input
              id="prep-time-through"
              type="date"
              value={throughDraft}
              min={fromDraft || undefined}
              onChange={(event) => setThroughDraft(event.target.value)}
              required
            />
            <button type="submit" className="secondary-button">Apply dates</button>
            <span>Dates use this browser's local time; shifts are Day (06:00–14:00), Evening (14:00–22:00), and Night (22:00–06:00).</span>
          </form>

          <section className="prep-time-filters" aria-label="Preparation time filters">
            <label htmlFor="prep-time-station">Kitchen station</label>
            <select id="prep-time-station" value={stationFilter} onChange={(event) => setStationFilter(event.target.value)}>
              <option value="all">All stations</option>
              <option value="unassigned">Unassigned</option>
              {stationOptions.map((station) => <option key={station.id} value={station.id}>{station.name}</option>)}
            </select>

            <label htmlFor="prep-time-dish">Dish</label>
            <select id="prep-time-dish" value={dishFilter} onChange={(event) => setDishFilter(event.target.value)}>
              <option value="all">All dishes</option>
              {dishOptions.map((dish) => <option key={dish.id} value={dish.id}>{dish.name}</option>)}
            </select>

            <label htmlFor="prep-time-shift">Shift</label>
            <select id="prep-time-shift" value={shiftFilter} onChange={(event) => setShiftFilter(event.target.value)}>
              <option value="all">All shifts</option>
              {shiftOptions.map((shift) => <option key={shift} value={shift}>{shift}</option>)}
            </select>
          </section>

          {error && (
            <section className="daily-report-error" role="alert">
              <div><strong>Could not load this report.</strong><p>{error}</p></div>
              <button type="button" className="secondary-button" disabled={loading} onClick={() => void loadReport()}>
                Try again
              </button>
            </section>
          )}

          {loading && (
            <section className="daily-report-state" role="status" aria-busy="true">
              Loading preparation-time report...
            </section>
          )}

          {!loading && !error && report && (
            <>
              {filteredItems.length === 0 ? (
                <section className="daily-report-empty prep-time-empty" role="status">
                  <strong>{allItems.length === 0 ? "No preparation records for this period." : "No records match these filters."}</strong>
                  <p>{allItems.length === 0
                    ? "Submitted kitchen items will appear here when the selected date range contains data."
                    : "Change or clear a filter to compare other preparation records."}</p>
                </section>
              ) : (
                <>
                  <section className="daily-report-summary prep-time-summary" aria-label="Filtered preparation-time summary">
                    <div><span>Matching records</span><strong>{filteredItems.length}</strong></div>
                    <div><span>Completed measurements</span><strong>{completedCount}</strong></div>
                    <div><span>Average completed time</span><strong>{formatDuration(averageSeconds)}</strong></div>
                    <div><span>In progress / invalid</span><strong>{inProgressCount} / {invalidCount}</strong></div>
                  </section>

                  <section className="prep-time-comparisons" aria-label="Preparation time comparisons">
                    <ComparisonSection title="By station" rows={comparisons.stationRows} />
                    <ComparisonSection title="By dish" rows={comparisons.dishRows} />
                    <ComparisonSection title="By shift" rows={comparisons.shiftRows} />
                  </section>

                  <section className="prep-time-details" aria-labelledby="prep-time-details-title">
                    <div className="daily-report-section-heading">
                      <div><p className="eyebrow">API RECORDS</p><h2 id="prep-time-details-title">Preparation details</h2></div>
                      <span>{filteredItems.length} matching items</span>
                    </div>
                    <div className="prep-time-table-scroll">
                      <table>
                        <thead>
                          <tr>
                            <th scope="col">Dish</th>
                            <th scope="col">Station</th>
                            <th scope="col">Shift</th>
                            <th scope="col">Started</th>
                            <th scope="col">Preparation time</th>
                            <th scope="col">Measurement</th>
                          </tr>
                        </thead>
                        <tbody>
                          {filteredItems.map((item) => {
                            const station = report.stationByDishId[item.dishId];
                            return (
                              <tr key={item.orderItemId}>
                                <th scope="row">{item.dishName}<small>Order #{item.orderId} · ×{item.quantity}</small></th>
                                <td>{station?.name ?? "Unassigned"}</td>
                                <td>{shiftForItem(item)}</td>
                                <td>{formatLocalTime(item)}</td>
                                <td>{formatDuration(validDuration(item))}</td>
                                <td>
                                  <span className={`prep-time-status prep-time-status-${item.preparationMeasurementStatus.toLowerCase()}`}>
                                    {item.preparationMeasurementStatus}
                                  </span>
                                  {item.preparationMeasurementStatus === "Invalid" && item.preparationValidationError && (
                                    <small className="prep-time-validation-error">{item.preparationValidationError}</small>
                                  )}
                                </td>
                              </tr>
                            );
                          })}
                        </tbody>
                      </table>
                    </div>
                  </section>
                </>
              )}
              <p className="daily-report-definition">
                Only completed, valid measurements contribute to averages. Station comparisons use each dish's current station assignment;
                shift buckets use the preparation start time (or creation time when preparation has not started) in browser local time.
              </p>
            </>
          )}
        </>
      )}
    </main>
  );
}
