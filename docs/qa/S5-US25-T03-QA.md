# S5-US25-T03 — QA Testing

**Date** — 2026-12-19 (Asia/Tomsk)

**Tester** — Shaik

**Environment** — Local macOS (arm64), isolated Docker Compose PostgreSQL 16, ASP.NET Core 8, React and headless Chrome 159.

**Branch** — `develop`

**Commit** — `0098ddf51be53cec847eeca80e74c4e3a78d268b`

## Scope

Kitchen order and submission visibility, dish status authorization, and waiter service for mixed-station dine-in and takeaway orders.

## Tests

- TC-01 — Station isolation for kitchen reads and status updates — **PASS**
  - All four kitchen read routes returned only the signed-in cook’s station items. Orders with no visible items were omitted from feeds, returned 404 on detail, and returned an empty submissions list. Unassigned cooks saw empty feeds and could not update a line.
  - Both cooks received HTTP 404 when updating the other station’s line or a draft line. The waiter confirmed the other station’s line stayed New and both submitted lines remained visible. Chrome showed each cook only their own dish and action. The cook feed returned HTTP 403 for a waiter and HTTP 401 for a request without a session.
- TC-02 — Dine-in and takeaway status workflow through service — **PASS**
  - The waiter submitted a mixed-station order of each type through the API. Each cook used the kitchen dashboard to advance their dish from New to Preparing to Ready. Ready persisted after reload. The API rejected skipping Preparing and serving before Ready with HTTP 409.
  - The waiter received exactly one ready notification per dish and marked all four dishes Served from the waiter screen. Final API reads confirmed the persisted Ready and Served states and timestamps.

## Summary

Passed: 2 | Failed: 0 | Blocked: 0

**Final Status** — PASS

All 10 focused xUnit tests also passed, including the PostgreSQL cook-scope test.
