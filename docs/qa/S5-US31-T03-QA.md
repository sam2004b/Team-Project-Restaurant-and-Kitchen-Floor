# S5-US31-T03 — QA Testing

**Date** — 2026-12-24 (Asia/Tomsk)

**Tester** — Shaik

**Environment** — Local macOS, ASP.NET Core API targeting .NET 8 and running on .NET 9.0.8, disposable PostgreSQL 18 with application migrations, and the production React build in headless Chrome 159.

**Branch** — `develop`

**Commit** — `67ddc09e341e4eeeca5243a7be3a93653c6bc904`

## Scope

Verified the lunch pricing snapshot and the lunch revenue breakdown through the reporting API and Sales Reports UI. Used the conventions in `docs/sprint-5/S5-US31-T01.md`, including the restaurant Administrator role for manager access and the Cancelled order state for voids. Refund recognition was tested using recorded refund entries in PostgreSQL.

## Tests

- TC-01 — Lunch pricing and local reporting boundaries — **PASS**
  - The 12:00–14:00 Tomsk window included 12:00 and excluded 14:00. Tests also covered the seconds before each cutoff, configured days, DST, and equal regular and lunch prices. The API included the opening midnight, excluded the preceding microsecond, and assigned the closing midnight to the next date. Invalid date inputs returned HTTP 400. An empty date returned no currency rows and showed the empty state in the UI.
- TC-02 — Refund, void, and completed-sales accounting — **PASS**
  - A RUB 25 refund posted the next day as −15 lunch and −10 regular. Refunding the remaining RUB 75 brought the mixed bill's net to zero while retaining RUB 100 in original gross sales. A EUR 0.02 refund reconciled to the cent. Split payments counted the same dish gross once. Cancelled and partially paid orders were excluded, later menu changes preserved saved classifications, and legacy lines appeared as unclassified. The UI showed negative refund-day net and zero RUB gross for that day.
- TC-03 — Multi-currency totals and display — **PASS**
  - The two-day report returned RUB 85 and USD 27 as separate net totals. Both matched completed sales in the sales performance endpoint. The UI displayed separate currency cards with lunch, regular, unclassified, gross, and net values, including zero USD lunch revenue.
- TC-04 — Manager-only access and restaurant isolation — **PASS**
  - Restaurant Administrators received HTTP 200 for their own restaurant. Anonymous requests returned 401. Waiter, Chef, Reception Manager, and Platform Admin without a restaurant context received 403. Restaurant and currency override inputs had no effect on a restaurant manager's results. The browser redirected signed-out users to login and redirected unauthorized staff to their own workspaces before sending a lunch revenue request.

## Summary

Passed: 4 | Failed: 0 | Blocked: 0

26 focused repository tests and 14 API and browser checks passed. The frontend build succeeded.

**Final Status** — PASS
