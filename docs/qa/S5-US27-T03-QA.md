# S5-US27-T03 — QA Testing

**Date** — 2026-12-22 (Asia/Tomsk)

**Tester** — Shaik

**Automated environment** — Local macOS arm64 with disposable Docker Compose PostgreSQL 16 and ASP.NET Core 8, React via Vite, and headless Chrome 159. The restaurant used Asia/Tomsk and the browser used America/Los_Angeles.

**Automated branch** — `develop`

**Automated commit** — `220aaa26c90b7dcba7de3abd27234baed4ff447d`

**Manual verification** — All four cases passed. Environment and revision were unspecified.

## Scope

Checked preparation times, order eligibility, and shift and date boundaries in the analytics API and admin report.

## Tests

- TC-01 — Completed preparation durations, totals and averages by station and dish — **PASS**
  - Nine completed lines totaled 1,080.5 seconds and averaged 120.0556 seconds. Multi-quantity lines counted once. Paid dine-in and unpaid takeaway preparations both contributed. The API preserved fractional seconds and counted a valid zero-second sample. Chrome displayed the rounded overall average, the cold-station average and the zero-second dish.
- TC-02 — Cancelled, draft, pending and preparing record eligibility — **PASS**
  - A cancelled order with ready and pending lines and an unsent draft contributed zero records. The API returned 11 matching records, nine duration samples, one pending line and one preparing line. Incomplete lines returned null averages when filtered individually, with dashes in Chrome. The focused InMemory test counted two inconsistent timestamp records separately and preserved the valid sample count and average.
- TC-03 — Restaurant-local shift and date boundaries — **PASS**
  - API and Chrome checks placed starts at and immediately around local 00:00, 06:00, 14:00 and 22:00 in the expected periods. Day, Evening and Night contained 2, 2 and 5 duration samples. The API attributed the full duration of a line that crossed midnight to its start day. The next local midnight started a new date, a two-day range returned 10 samples, and an empty date returned zero records and a null average. Chrome showed the expected shift averages, date results and empty state. The focused daylight-saving test verified 23-hour and 25-hour dates.
- TC-04 — Station filter consistency when the selected date changes — **PASS**
  - Passed during the manual recheck.

## Summary

Passed: 4 | Failed: 0 | Blocked: 0

**Final Status** — PASS based on manual verification
