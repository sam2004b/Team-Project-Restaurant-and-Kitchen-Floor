import { useCallback, useEffect, useRef, useState } from "react";
import { Link } from "react-router-dom";
import {
  getSelectedRestaurantId,
  getSalesPerformance,
  getLunchRevenue,
} from "./services/api";
import type { LunchRevenueResponse, SalesPerformanceResponse } from "./services/api";
import { useAuth } from "./services/AuthContext";
import "./daily-reports.css";

function localDateInputValue(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function addDays(date: Date, days: number): Date {
  const copy = new Date(date);
  copy.setDate(copy.getDate() + days);
  return copy;
}

function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : "Could not load sales reports.";
}

function formatAmount(amount: number, currencyCode: string): string {
  return `${amount.toLocaleString(undefined, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })} ${currencyCode}`;
}

export default function SalesReportsPage() {
  const { account } = useAuth();
  const accountRestaurantId = Number(account?.restaurantId);
  const restaurantId = account?.role === "PlatformAdmin"
    ? getSelectedRestaurantId() ?? accountRestaurantId
    : accountRestaurantId;
  const hasRestaurant = Number.isSafeInteger(restaurantId) && restaurantId > 0;
  const today = new Date();
  const [fromDate, setFromDate] = useState(() => localDateInputValue(addDays(today, -6)));
  const [throughDate, setThroughDate] = useState(() => localDateInputValue(today));
  const [report, setReport] = useState<SalesPerformanceResponse | null>(null);
  const [lunchReport, setLunchReport] = useState<LunchRevenueResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const requestVersion = useRef(0);

  const loadReport = useCallback(async () => {
    const version = ++requestVersion.current;
    if (!hasRestaurant || !fromDate || !throughDate) {
      setReport(null);
      setLoading(false);
      setError(null);
      return;
    }
    if (throughDate < fromDate) {
      setReport(null);
      setLoading(false);
      setError("Through date must be on or after from date.");
      return;
    }

    setLoading(true);
    setError(null);
    try {
      const [response, lunchResponse] = await Promise.all([
        getSalesPerformance(fromDate, throughDate),
        getLunchRevenue(fromDate, throughDate),
      ]);
      if (response.fromDate !== fromDate || response.throughDate !== throughDate) {
        throw new Error("The reporting API returned results for a different date range.");
      }
      if (lunchResponse.fromDate !== fromDate || lunchResponse.throughDate !== throughDate) {
        throw new Error("The lunch reporting API returned results for a different date range.");
      }
      if (response.timeZoneId !== lunchResponse.timeZoneId) {
        throw new Error("The reporting APIs returned inconsistent restaurant time zones.");
      }
      if (version === requestVersion.current) {
        setReport(response);
        setLunchReport(lunchResponse);
      }
    } catch (caught) {
      if (version === requestVersion.current) setError(errorMessage(caught));
    } finally {
      if (version === requestVersion.current) setLoading(false);
    }
  }, [fromDate, hasRestaurant, throughDate]);

  const visibleReport = report?.fromDate === fromDate && report.throughDate === throughDate
    ? report
    : null;
  const visibleLunchReport = lunchReport?.fromDate === fromDate &&
    lunchReport.throughDate === throughDate
    ? lunchReport
    : null;
  useEffect(() => {
    void loadReport();
    return () => {
      requestVersion.current += 1;
    };
  }, [loadReport]);

  const dishesByCurrency = visibleReport
    ? [...new Set(visibleReport.bestSellingDishes.map((dish) => dish.currencyCode))]
      .map((currencyCode) => ({
        currencyCode,
        dishes: visibleReport.bestSellingDishes.filter((dish) => dish.currencyCode === currencyCode),
      }))
    : [];
  const noActivity = visibleReport?.orderCount === 0 &&
    visibleReport.revenueByCurrency.length === 0 &&
    visibleReport.completedRevenueByCurrency.length === 0 &&
    visibleReport.bestSellingDishes.length === 0;

  return (
    <main className="page admin-page staff-page daily-reports-page">
      <header className="admin-header">
        <div>
          <p className="eyebrow">RESTAURANT OPERATIONS / REPORTING</p>
          <h1>Sales reports</h1>
          <p className="subtitle">Review completed sales, cash reconciliation, and best-selling dishes.</p>
        </div>
        <button
          className="secondary-button"
          type="button"
          disabled={loading || !hasRestaurant}
          onClick={() => void loadReport()}
        >
          {loading ? "Refreshing..." : "Refresh report"}
        </button>
      </header>

      {!hasRestaurant && (
        <section className="staff-card" role="status">
          <p>Select a restaurant to review its sales reports.</p>
          <Link className="secondary-button" to="/admin/staff">Choose a restaurant</Link>
        </section>
      )}

      {hasRestaurant && (
        <>
          <form className="daily-report-date-filter sales-report-date-filter" onSubmit={(event) => event.preventDefault()}>
            <label htmlFor="sales-report-from">From</label>
            <input
              id="sales-report-from"
              type="date"
              value={fromDate}
              max={throughDate || undefined}
              onChange={(event) => setFromDate(event.target.value)}
            />
            <label htmlFor="sales-report-through">Through</label>
            <input
              id="sales-report-through"
              type="date"
              value={throughDate}
              min={fromDate || undefined}
              onChange={(event) => setThroughDate(event.target.value)}
            />
          </form>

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
              Loading sales report...
            </section>
          )}

          {!loading && !error && (!fromDate || !throughDate) && (
            <section className="daily-report-state" role="status">
              Select both dates to view the sales report.
            </section>
          )}

          {visibleReport && (
            <>
              <section className="sales-report-navigation" aria-label="Report navigation">
                <Link className="sales-report-nav-card" to="/admin/daily-reports">
                  <span>Daily</span>
                  <strong>Daily revenue &amp; orders</strong>
                  <small>View a single restaurant-local date</small>
                </Link>
                <a className="sales-report-nav-card active" href="#best-selling-dishes">
                  <span>Period</span>
                  <strong>Best-selling dishes</strong>
                  <small>Ranked by completed dish sales</small>
                </a>
                <a className="sales-report-nav-card" href="#lunch-revenue">
                  <span>Pricing</span>
                  <strong>Lunch &amp; regular revenue</strong>
                  <small>Compare completed sales by price type</small>
                </a>
                <a className="sales-report-nav-card" href="#sales-reconciliation">
                  <span>Revenue</span>
                  <strong>Sales reconciliation</strong>
                  <small>Compare cash and completed sales</small>
                </a>
              </section>

              {noActivity && (
                <section className="daily-report-empty" role="status">
                  <strong>No sales activity recorded for this period.</strong>
                  <p>There are no orders, payments, completed sales, or dish sales in the selected restaurant-local dates.</p>
                </section>
              )}

              <section className="daily-report-summary" aria-label="Sales report summary">
                <div><span>Orders created</span><strong>{visibleReport.orderCount}</strong></div>
                <div><span>Reporting currencies</span><strong>{visibleReport.revenueByCurrency.length}</strong></div>
                <div><span>Restaurant period</span><strong>{visibleReport.fromDate} to {visibleReport.throughDate}</strong><small>{visibleReport.timeZoneId}</small></div>
              </section>

              <section id="sales-reconciliation" className="daily-report-revenue">
                <div className="daily-report-section-heading">
                  <div><p className="eyebrow">REVENUE</p><h2>Sales reconciliation</h2></div>
                  <span>{visibleReport.fromDate} through {visibleReport.throughDate}</span>
                </div>
                <div className="sales-revenue-grid">
                  <div>
                    <h3>Recorded cash revenue</h3>
                    {visibleReport.revenueByCurrency.length === 0
                      ? <p className="daily-report-no-revenue">No revenue recorded for this period.</p>
                      : <ul>{visibleReport.revenueByCurrency.map((item) => (
                          <li key={item.currencyCode}>
                            <span>{item.currencyCode}</span>
                            <strong>{formatAmount(item.revenue, item.currencyCode)}</strong>
                          </li>
                        ))}</ul>}
                  </div>
                  <div>
                    <h3>Completed sales revenue</h3>
                    {visibleReport.completedRevenueByCurrency.length === 0
                      ? <p className="daily-report-no-revenue">No completed sales recorded for this period.</p>
                      : <ul>{visibleReport.completedRevenueByCurrency.map((item) => (
                          <li key={item.currencyCode}>
                            <span>{item.currencyCode}</span>
                            <strong>{formatAmount(item.revenue, item.currencyCode)}</strong>
                          </li>
                        ))}</ul>}
                  </div>
                </div>
              </section>

              <section id="lunch-revenue" className="daily-report-revenue lunch-revenue-section">
                <div className="daily-report-section-heading">
                  <div><p className="eyebrow">PRICING BREAKDOWN</p><h2>Lunch and regular revenue</h2></div>
                  <span>{visibleLunchReport?.timeZoneId ?? visibleReport.timeZoneId}</span>
                </div>
                {visibleLunchReport?.revenueByCurrency.length === 0 ? (
                  <p className="daily-report-no-revenue">No lunch or regular revenue recorded for this period.</p>
                ) : (
                  <div className="lunch-revenue-grid">
                    {visibleLunchReport?.revenueByCurrency.map((item) => (
                      <article className="lunch-currency-card" key={item.currencyCode}>
                        <div className="lunch-currency-heading">
                          <div>
                            <span>Currency</span>
                            <strong>{item.currencyCode}</strong>
                          </div>
                          <div>
                            <span>Net total</span>
                            <strong>{formatAmount(item.totalRevenue, item.currencyCode)}</strong>
                          </div>
                        </div>
                        <div className="lunch-revenue-breakdown">
                          <div>
                            <span>Lunch</span>
                            <strong>{formatAmount(item.lunchRevenue, item.currencyCode)}</strong>
                            <small>{formatAmount(item.lunchGrossSales, item.currencyCode)} gross sales</small>
                          </div>
                          <div>
                            <span>Regular</span>
                            <strong>{formatAmount(item.nonLunchRevenue, item.currencyCode)}</strong>
                            <small>{formatAmount(item.nonLunchGrossSales, item.currencyCode)} gross sales</small>
                          </div>
                          <div>
                            <span>Unclassified</span>
                            <strong>{formatAmount(item.unclassifiedRevenue, item.currencyCode)}</strong>
                            <small>{formatAmount(item.unclassifiedGrossSales, item.currencyCode)} gross sales</small>
                          </div>
                        </div>
                      </article>
                    ))}
                  </div>
                )}
                <p className="daily-report-definition">
                  Net revenue is allocated across lunch, regular and unclassified historical sales.
                  Gross sales show recorded dish values separately and are not reduced by refunds.
                </p>
              </section>

              <section id="best-selling-dishes" className="daily-report-revenue sales-dishes-section">
                <div className="daily-report-section-heading">
                  <div><p className="eyebrow">COMPLETED DISH SALES</p><h2>Best-selling dishes</h2></div>
                  <span>{visibleReport.bestSellingDishes.length} ranked dish rows</span>
                </div>
                {dishesByCurrency.length === 0 ? (
                  <p className="daily-report-no-revenue">No completed dish sales for this period.</p>
                ) : dishesByCurrency.map(({ currencyCode, dishes }) => (
                  <div className="sales-dish-currency" key={currencyCode}>
                    <h3>{currencyCode}</h3>
                    <div className="sales-dishes-table-wrap">
                      <table className="sales-dishes-table">
                        <thead>
                          <tr>
                            <th scope="col">Rank</th>
                            <th scope="col">Dish</th>
                            <th scope="col">Units sold</th>
                            <th scope="col">Gross sales</th>
                          </tr>
                        </thead>
                        <tbody>
                          {dishes.map((dish) => (
                            <tr key={`${dish.currencyCode}-${dish.dishId}`}>
                              <td><span className="sales-rank">{dish.rank}</span></td>
                              <td><strong>{dish.dishName}</strong></td>
                              <td>{dish.unitsSold}</td>
                              <td>{formatAmount(dish.grossSales, dish.currencyCode)}</td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  </div>
                ))}
                <p className="daily-report-definition">
                  Rankings include completed, submitted, ready and served dish lines. Gross dish sales exclude refunds,
                  bill-level discounts and taxes and should not be treated as net cash revenue.
                </p>
              </section>
            </>
          )}
        </>
      )}
    </main>
  );
}
