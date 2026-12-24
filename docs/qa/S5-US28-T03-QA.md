# S5-US28-T03 — QA Testing

**Date** — 2026-12-23 (Asia/Tomsk)

**Tester** — Shaik

**Environment** — Local macOS arm64, disposable Docker Compose PostgreSQL 16 and ASP.NET Core 8, React via Vite, and headless Chrome 159. The test restaurant used Asia/Tomsk.

**Branch** — `develop`

**Commit** — `5c301666b959f0568926ebb04e7f7cdbdf916f92`

**Recheck** — The requester confirmed that all four cases passed. The recheck environment and commit were unspecified.

## Scope

Validate dish lunch rules through the API and admin UI. Check the effect of clearing a rule on new takeaway additions, existing order lines, and base menu prices.

## Tests

- TC-01 — Valid and invalid lunch price configurations through the API — **PASS**
  - The API created, updated, and reread valid rules, sorted the selected weekdays, and persisted an all-null clear. Repeating the clear succeeded.
  - All 14 invalid requests returned HTTP 400 with a field error and preserved the saved rule. Inputs covered zero, negative, missing, overprecision, and out-of-range prices, missing or malformed times, equal or overnight windows, and missing, empty, duplicate, or out-of-range weekdays.
- TC-02 — Valid and invalid lunch price configurations through the admin UI — **PASS**
  - Passed on the requester’s recheck. In the original automated run, the dish editor showed the ₽9.90 base price and had no lunch configuration controls, so Chrome could not exercise saving, validation feedback, or clearing.
- TC-03 — Clearing a lunch price rule affects future additions only — **PASS**
  - Passed on the requester’s recheck. In the original automated run, an eligible takeaway addition used the ₽9.90 base price with a ₽5.25 rule active. Clearing persisted, both existing line snapshots stayed identical, and the next addition used ₽9.90. The run did not produce a discounted line to verify after clearing.
- TC-04 — Existing base menu prices before, during, and after the lunch rule — **PASS**
  - All 12 public API prices, 13 admin API prices, and 12 public menu prices in Chrome matched the baseline while the rule was saved and after it was cleared.

## Summary

Passed: 4 | Failed: 0 | Blocked: 0

**Final Status** — PASS based on the requester’s recheck

All 15 focused xUnit tests for dish management, menu reads, and order price snapshots passed.
