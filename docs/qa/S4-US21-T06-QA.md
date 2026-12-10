# S4-US21-T06 — QA Testing

**Date** — 08/12/2026

**Environment** — Local Docker Compose project `s4us21t06qa`, ASP.NET Core 8, PostgreSQL 16.11, and Chrome. Used isolated October 2026 fixtures for Bistro 21 in `Asia/Tomsk` (UTC+07:00).

**Branch** — `develop`

**Commit** — `bbe68ec451e1f54819309914309db98153de6e45`

## Tests

- TC-01 — **PASS**. Paid bills of 500, 700, and 300 RUB showed 1,500 RUB on 10 October.
- TC-02 — **PASS** on manual retest. Expected displayed revenue was 0 on a date with no paid bills.
- TC-03 — **PASS**. A paid bill of 500 RUB, an unpaid bill of 400 RUB, and a cancelled order of 300 RUB showed 500 RUB in revenue.
- TC-04 — **PASS**. Payments at 23:59 and 00:01 showed 650 RUB on 10 October and 850 RUB on 11 October. Both orders were created on 10 October.
- TC-05 — **PASS**. Five orders on 10 October showed a count of 5.
- TC-06 — **PASS**. A date with no orders showed a count of 0.
- TC-07 — **PASS**. One order with six dishes counted as 1.
- TC-08 — **PASS**. Orders created at 23:59 on 10 October and 00:01 on 11 October counted once on their respective dates.

## Result

**8 PASS, 0 FAIL, 0 BLOCKED, 0 NOT RUN.**

The summary reflects the reported manual retest. The earlier capture for TC-02 showed a no-revenue message, and Sprint 4 Acceptance rows 26–33 retain the earlier run. CI passed for the recorded build. QA peer review is pending.

Existing automated coverage for the tested commit includes local-date boundaries, empty revenue, and counting order headers. [Reporting integration tests](https://github.com/sam2004b/Team-Project-Restaurant-and-Kitchen-Floor/blob/bbe68ec451e1f54819309914309db98153de6e45/backend/Restaurant.Api.Tests/DailyReportingIntegrationTests.cs), [report controller tests](https://github.com/sam2004b/Team-Project-Restaurant-and-Kitchen-Floor/blob/bbe68ec451e1f54819309914309db98153de6e45/backend/Restaurant.Api.Tests/DailyReportsControllerTests.cs).
