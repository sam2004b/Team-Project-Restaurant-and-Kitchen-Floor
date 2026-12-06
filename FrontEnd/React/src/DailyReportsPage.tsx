import { useCallback, useEffect, useState } from "react";
import { getDailyOrderCountReport, getDailyRevenueReport } from "./services/api";
import type { DailyOrderCountReportResponse, DailyRevenueReportResponse } from "./services/api";
import "./daily-reports.css";

function localDateValue(): string {
  const now = new Date();
  const local = new Date(now.getTime() - now.getTimezoneOffset() * 60000);
  return local.toISOString().slice(0, 10);
}

function formatMoney(amount: number, currency: string): string {
  return new Intl.NumberFormat(undefined, {
    style: "currency",
    currency,
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount);
}

function reportError(error: unknown): string {
  return error instanceof Error ? error.message : "The daily report could not be loaded.";
}

export default function DailyReportsPage() {
  const [selectedDate, setSelectedDate] = useState(localDateValue);
  const [revenue, setRevenue] = useState<DailyRevenueReportResponse | null>(null);
  const [orders, setOrders] = useState<DailyOrderCountReportResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadReports = useCallback(async () => {
    setLoading(true);
    setError(null);
    setRevenue(null);
    setOrders(null);
    try {
      const [revenueResult, orderResult] = await Promise.all([
        getDailyRevenueReport(selectedDate),
        getDailyOrderCountReport(selectedDate),
      ]);
      setRevenue(revenueResult);
      setOrders(orderResult);
    } catch (caught) {
      setError(reportError(caught));
    } finally {
      setLoading(false);
    }
  }, [selectedDate]);

  useEffect(() => { void loadReports(); }, [loadReports]);

  const totalCurrencyCount = revenue?.revenueByCurrency.length ?? 0;
  const timeZone = revenue?.timeZoneId ?? orders?.timeZoneId;

  return (
    <main className="page admin-page staff-page daily-reports-page">
      <header className="admin-header daily-reports-header">
        <div>
          <p className="eyebrow">RESTAURANT OPERATIONS / REPORTS</p>
          <h1>Daily reports</h1>
          <p className="subtitle">Review daily revenue and order volume for your restaurant.</p>
        </div>
        <button className="secondary-button" type="button" onClick={() => void loadReports()} disabled={loading}>
          {loading ? "Refreshing..." : "Refresh report"}
        </button>
      </header>

      <section className="daily-report-toolbar" aria-label="Report date">
        <label htmlFor="daily-report-date">Report date</label>
        <input id="daily-report-date" type="date" value={selectedDate}
          max={localDateValue()} onChange={(event) => setSelectedDate(event.target.value)} />
        {timeZone && <span>Restaurant time zone: <strong>{timeZone}</strong></span>}
      </section>

      {error && <section className="staff-notice error daily-report-error" role="alert">
        <strong>Could not load daily reports</strong>
        <p>{error}</p>
        <button className="secondary-button" type="button" onClick={() => void loadReports()}>Try again</button>
      </section>}

      {!error && <>
        <section className="daily-report-metrics" aria-label="Daily report summary">
          <article className="daily-report-card daily-report-revenue-card">
            <div className="daily-report-card-top"><span>DAILY REVENUE</span><span className="daily-report-icon">$</span></div>
            {loading ? <div className="daily-report-skeleton" /> : totalCurrencyCount === 0
              ? <strong className="daily-report-main-value">—</strong>
              : <div className="daily-report-currency-totals">
                {revenue?.revenueByCurrency.map((item) => (
                  <strong className="daily-report-main-value" key={item.currencyCode}>
                    {formatMoney(item.amount, item.currencyCode)}
                  </strong>
                ))}
              </div>}
            <p>{loading ? "Loading revenue..." : totalCurrencyCount === 0 ? "No recorded payments for this day" : "Recorded payments, grouped by currency"}</p>
          </article>
          <article className="daily-report-card daily-report-orders-card">
            <div className="daily-report-card-top"><span>DAILY ORDERS</span><span className="daily-report-icon">#</span></div>
            {loading ? <div className="daily-report-skeleton" /> : <strong className="daily-report-main-value">{orders?.orderCount ?? "—"}</strong>}
            <p>{loading ? "Loading orders..." : "Unique order records created on this day"}</p>
          </article>
        </section>

        <section className="daily-report-table-panel">
          <div className="daily-report-section-heading">
            <div><p className="eyebrow">PAYMENT SUMMARY</p><h2>Revenue by currency</h2></div>
            <span>{selectedDate}</span>
          </div>
          {loading ? <div className="daily-report-table-loading" role="status">Loading daily revenue...</div>
            : !revenue || revenue.revenueByCurrency.length === 0
              ? <div className="daily-report-empty"><strong>No revenue recorded</strong><p>There are no payment transactions for the selected restaurant day.</p></div>
              : <div className="daily-report-table-wrap">
                <table className="daily-report-table">
                  <thead><tr><th>Currency</th><th>Revenue</th><th>Report date</th></tr></thead>
                  <tbody>{revenue.revenueByCurrency.map((item) => (
                    <tr key={item.currencyCode}><td><strong>{item.currencyCode}</strong></td>
                      <td>{formatMoney(item.amount, item.currencyCode)}</td><td>{revenue.date}</td></tr>
                  ))}</tbody>
                </table>
              </div>}
          <p className="daily-report-footnote">Revenue is based on payment transactions recorded during the selected restaurant-local day. Refunds reduce revenue. Unpaid bills without payment transactions add no revenue.</p>
        </section>
      </>}
    </main>
  );
}
