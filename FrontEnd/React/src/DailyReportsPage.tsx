import { useCallback, useEffect, useRef, useState } from "react";
import { Link } from "react-router-dom";
import {
  getDailyOrderCount,
  getDailyRevenue,
  getSelectedRestaurantId,
} from "./services/api";
import type {
  DailyOrderCountResponse,
  DailyRevenueResponse,
} from "./services/api";
import { useAuth } from "./services/AuthContext";
import "./daily-reports.css";

type DailyReport = {
  date: string;
  timeZoneId: string;
  orderCount: number;
  revenueByCurrency: DailyRevenueResponse["revenueByCurrency"];
};

function localDateInputValue(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function readableDate(date: string): string {
  return new Date(`${date}T00:00:00`).toLocaleDateString(undefined, {
    weekday: "long",
    year: "numeric",
    month: "long",
    day: "numeric",
  });
}

function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : "Could not load the daily report.";
}

export default function DailyReportsPage() {
  const { account } = useAuth();
  const accountRestaurantId = Number(account?.restaurantId);
  const restaurantId = account?.role === "PlatformAdmin"
    ? getSelectedRestaurantId() ?? accountRestaurantId
    : accountRestaurantId;
  const hasRestaurant = Number.isSafeInteger(restaurantId) && restaurantId > 0;
  const [date, setDate] = useState(() => localDateInputValue(new Date()));
  const [report, setReport] = useState<DailyReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const requestVersion = useRef(0);

  const loadReport = useCallback(async () => {
    const version = ++requestVersion.current;
    if (!hasRestaurant || !date) {
      setReport(null);
      setLoading(false);
      setError(null);
      return;
    }

    setLoading(true);
    setError(null);
    try {
      const [revenue, orders]: [DailyRevenueResponse, DailyOrderCountResponse] = await Promise.all([
        getDailyRevenue(date),
        getDailyOrderCount(date),
      ]);
      if (revenue.date !== date || orders.date !== date) {
        throw new Error("The reporting API returned results for a different date.");
      }
      if (revenue.timeZoneId !== orders.timeZoneId) {
        throw new Error("The reporting API returned inconsistent restaurant time zones.");
      }
      if (version === requestVersion.current) {
        setReport({
          date,
          timeZoneId: revenue.timeZoneId,
          orderCount: orders.orderCount,
          revenueByCurrency: revenue.revenueByCurrency,
        });
      }
    } catch (caught) {
      if (version === requestVersion.current) setError(errorMessage(caught));
    } finally {
      if (version === requestVersion.current) setLoading(false);
    }
  }, [date, hasRestaurant]);

  useEffect(() => {
    void loadReport();
    return () => {
      requestVersion.current += 1;
    };
  }, [loadReport]);

  const visibleReport = report?.date === date ? report : null;
  const noActivity = visibleReport?.orderCount === 0 &&
    visibleReport.revenueByCurrency.length === 0;

  return (
    <main className="page admin-page staff-page daily-reports-page">
      <header className="admin-header">
        <div>
          <p className="eyebrow">RESTAURANT OPERATIONS / REPORTING</p>
          <h1>Daily revenue &amp; orders</h1>
          <p className="subtitle">Review recorded payments and the number of orders created on a restaurant-local date.</p>
        </div>
        <div className="daily-report-header-actions">
          <Link className="secondary-button" to="/admin/reports">Sales reports</Link>
          <button
            className="secondary-button"
            type="button"
            disabled={loading || !hasRestaurant || !date}
            onClick={() => void loadReport()}
          >
            {loading ? "Refreshing..." : "Refresh report"}
          </button>
        </div>
      </header>

      {!hasRestaurant && (
        <section className="staff-card" role="status">
          <p>Select a restaurant to review its daily revenue and order count.</p>
          <Link className="secondary-button" to="/admin/staff">Choose a restaurant</Link>
        </section>
      )}

      {hasRestaurant && (
        <>
          <form className="daily-report-date-filter" onSubmit={(event) => event.preventDefault()}>
            <label htmlFor="daily-report-date">Report date</label>
            <input
              id="daily-report-date"
              type="date"
              value={date}
              onChange={(event) => setDate(event.target.value)}
              aria-describedby="daily-report-date-help"
            />
            <span id="daily-report-date-help">Dates use the restaurant's configured time zone.</span>
          </form>

          {error && (
            <section className="daily-report-error" role="alert">
              <div>
                <strong>Could not load this report.</strong>
                <p>{error}</p>
              </div>
              <button type="button" className="secondary-button" disabled={loading} onClick={() => void loadReport()}>
                Try again
              </button>
            </section>
          )}

          {loading && !visibleReport && (
            <section className="daily-report-state" role="status" aria-busy="true">
              Loading daily report...
            </section>
          )}

          {!loading && !error && !date && (
            <section className="daily-report-state" role="status">
              Select a date to view its report.
            </section>
          )}

          {visibleReport && (
            <>
              <section className="daily-report-summary" aria-label="Daily report summary">
                <div>
                  <span>Orders created</span>
                  <strong>{visibleReport.orderCount}</strong>
                </div>
                <div>
                  <span>Revenue currencies</span>
                  <strong>{visibleReport.revenueByCurrency.length}</strong>
                </div>
                <div>
                  <span>Restaurant date</span>
                  <strong>{readableDate(visibleReport.date)}</strong>
                  <small>{visibleReport.timeZoneId}</small>
                </div>
              </section>

              {noActivity && (
                <section className="daily-report-empty" role="status">
                  <strong>No activity recorded for this date.</strong>
                  <p>There are no orders or recorded payments in the selected restaurant-local day.</p>
                </section>
              )}

              <section className="daily-report-revenue" aria-labelledby="daily-report-revenue-heading">
                <div className="daily-report-section-heading">
                  <div>
                    <p className="eyebrow">RECORDED PAYMENTS</p>
                    <h2 id="daily-report-revenue-heading">Revenue by currency</h2>
                  </div>
                  <span>{readableDate(visibleReport.date)}</span>
                </div>
                {visibleReport.revenueByCurrency.length === 0 ? (
                  <p className="daily-report-no-revenue">No revenue recorded for this date.</p>
                ) : (
                  <ul>
                    {visibleReport.revenueByCurrency.map(({ currencyCode, amount }) => (
                      <li key={currencyCode}>
                        <span>{currencyCode}</span>
                        <strong>{amount.toLocaleString(undefined, {
                          minimumFractionDigits: 2,
                          maximumFractionDigits: 2,
                        })} {currencyCode}</strong>
                      </li>
                    ))}
                  </ul>
                )}
              </section>
              <p className="daily-report-definition">
                Revenue reflects payments and refunds recorded on this date; unpaid bills are not counted.
                Order count is based on order headers, not dish lines.
              </p>
            </>
          )}
        </>
      )}
    </main>
  );
}
