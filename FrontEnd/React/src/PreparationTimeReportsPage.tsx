import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Link } from "react-router-dom";
import { getPreparationTimeAnalytics } from "./services/api";
import type { PreparationAnalyticsResponse } from "./services/api";
import { useAuth } from "./services/AuthContext";
import "./daily-reports.css";
import "./preparation-time-reports.css";

type ComparisonRow = {
  key: string;
  label: string;
  recordCount: number;
  sampleCount: number;
  averageSeconds: number | null;
};

function localDateInputValue(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : "Could not load preparation-time data.";
}

function formatDuration(seconds: number | null): string {
  if (seconds == null || !Number.isFinite(seconds) || seconds < 0) return "\u2014";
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

function stationRows(report: PreparationAnalyticsResponse): ComparisonRow[] {
  return report.byStation
    .map((row) => ({
      key: row.stationId == null ? "unassigned" : `station-${row.stationId}`,
      label: row.stationName,
      recordCount: row.metrics.recordCount,
      sampleCount: row.metrics.sampleCount,
      averageSeconds: row.metrics.averageDurationSeconds,
    }))
    .sort((first, second) =>
      (second.averageSeconds ?? -1) - (first.averageSeconds ?? -1) ||
      first.label.localeCompare(second.label));
}

function dishRows(report: PreparationAnalyticsResponse): ComparisonRow[] {
  return report.byDish
    .map((row) => ({
      key: `dish-${row.dishId}`,
      label: row.dishName,
      recordCount: row.metrics.recordCount,
      sampleCount: row.metrics.sampleCount,
      averageSeconds: row.metrics.averageDurationSeconds,
    }))
    .sort((first, second) =>
      (second.averageSeconds ?? -1) - (first.averageSeconds ?? -1) ||
      first.label.localeCompare(second.label));
}

function shiftRows(report: PreparationAnalyticsResponse): ComparisonRow[] {
  const order = { Day: 0, Evening: 1, Night: 2 };
  return report.byShift
    .map((row) => ({
      key: `shift-${row.shift}`,
      label: row.shift,
      recordCount: row.metrics.recordCount,
      sampleCount: row.metrics.sampleCount,
      averageSeconds: row.metrics.averageDurationSeconds,
    }))
    .sort((first, second) =>
      order[first.label as keyof typeof order] - order[second.label as keyof typeof order]);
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
                  <td>{row.sampleCount} / {row.recordCount}</td>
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
  const [report, setReport] = useState<PreparationAnalyticsResponse | null>(null);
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
    try {
      const stationId = stationFilter === "all" || stationFilter === "unassigned"
        ? undefined
        : Number(stationFilter);
      const response = await getPreparationTimeAnalytics(fromDate, throughDate, {
        stationId,
        dishId: dishFilter === "all" ? undefined : Number(dishFilter),
        shift: shiftFilter === "all"
          ? undefined
          : shiftFilter as "Day" | "Evening" | "Night",
        unassignedOnly: stationFilter === "unassigned",
      });
      if (response.restaurantId !== restaurantId ||
          response.fromDate !== fromDate ||
          response.throughDate !== throughDate) {
        throw new Error("The reporting API returned data for an unexpected restaurant or date range.");
      }
      if (version === requestVersion.current) setReport(response);
    } catch (caught) {
      if (version === requestVersion.current) setError(errorMessage(caught));
    } finally {
      if (version === requestVersion.current) setLoading(false);
    }
  }, [dishFilter, fromDate, hasRestaurant, restaurantId, shiftFilter, stationFilter, throughDate]);

  useEffect(() => {
    void loadReport();
    return () => {
      requestVersion.current += 1;
    };
  }, [loadReport]);

  const visibleReport = useMemo(() =>
    report?.fromDate === fromDate && report.throughDate === throughDate ? report : null,
  [fromDate, report, throughDate]);

  const stationOptions = visibleReport?.byStation ?? [];
  const dishOptions = visibleReport?.byDish ?? [];
  const totals = visibleReport?.totals;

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
            <span>Dates use the restaurant's configured time zone. Shifts are Day (06:00–14:00), Evening (14:00–22:00), and Night (22:00–06:00).</span>
          </form>

          <section className="prep-time-filters" aria-label="Preparation time filters">
            <label htmlFor="prep-time-station">Kitchen station</label>
            <select id="prep-time-station" value={stationFilter} onChange={(event) => setStationFilter(event.target.value)}>
              <option value="all">All stations</option>
              {stationOptions.some((station) => station.stationId == null) && (
                <option value="unassigned">Unassigned</option>
              )}
              {stationOptions.filter((station) => station.stationId != null).map((station) => (
                <option key={station.stationId} value={station.stationId!}>{station.stationName}</option>
              ))}
            </select>

            <label htmlFor="prep-time-dish">Dish</label>
            <select id="prep-time-dish" value={dishFilter} onChange={(event) => setDishFilter(event.target.value)}>
              <option value="all">All dishes</option>
              {dishOptions.map((dish) => (
                <option key={dish.dishId} value={dish.dishId}>{dish.dishName}</option>
              ))}
            </select>

            <label htmlFor="prep-time-shift">Shift</label>
            <select id="prep-time-shift" value={shiftFilter} onChange={(event) => setShiftFilter(event.target.value)}>
              <option value="all">All shifts</option>
              {["Day", "Evening", "Night"].map((shift) => (
                <option key={shift} value={shift}>{shift}</option>
              ))}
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

          {!loading && !error && visibleReport && totals && (
            <>
              {totals.recordCount === 0 ? (
                <section className="daily-report-empty prep-time-empty" role="status">
                  <strong>No preparation records for this period.</strong>
                  <p>Submitted kitchen items will appear here when the selected date range contains data.</p>
                </section>
              ) : (
                <>
                  <section className="daily-report-summary prep-time-summary" aria-label="Filtered preparation-time summary">
                    <div><span>Matching records</span><strong>{totals.recordCount}</strong></div>
                    <div><span>Completed measurements</span><strong>{totals.sampleCount}</strong></div>
                    <div><span>Average completed time</span><strong>{formatDuration(totals.averageDurationSeconds)}</strong></div>
                    <div><span>In progress / invalid</span><strong>{totals.inProgressCount} / {totals.invalidCount}</strong></div>
                  </section>

                  <section className="prep-time-comparisons" aria-label="Preparation time comparisons">
                    <ComparisonSection title="By station" rows={stationRows(visibleReport)} />
                    <ComparisonSection title="By dish" rows={dishRows(visibleReport)} />
                    <ComparisonSection title="By shift" rows={shiftRows(visibleReport)} />
                  </section>
                </>
              )}
              <p className="daily-report-definition">
                Only completed, valid measurements contribute to averages. Station comparisons use each dish's current station assignment;
                shift buckets use restaurant-local preparation start time (or creation time for incomplete records).
              </p>
            </>
          )}
        </>
      )}
    </main>
  );
}
