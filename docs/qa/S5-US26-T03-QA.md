# S5-US26-T03 — QA Testing

**Date** — 2026-12-19 (Asia/Tomsk)

**Tester** — Shaik

**Environment** — Automated baseline on local macOS (arm64) with isolated Docker Compose PostgreSQL 16, ASP.NET Core 8, React via Vite, and headless Chrome 159. Manual verification environment and revision were not supplied.

**Branch** — `develop` (automated baseline)

**Commit** — `cfe2bab7dbdc61ddae84f125c1e627afb18791fc` (automated baseline)

## Scope

Validate lunch price rules through the API and admin UI. Check that clearing a rule applies only to future additions, preserves existing order line prices, and leaves base menu prices unchanged.

## Tests

TC-01 and TC-02 reflect manual verification. TC-03 reflects the automated baseline.

- TC-01 — Valid and invalid lunch price configurations through API and UI — **PASS**
- TC-02 — Clearing a lunch price rule affects future additions only — **PASS**
- TC-03 — Existing menu prices during ordinary order additions — **PASS**
  - In the disposable database, two takeaway additions of Margherita Pizza used its ₽9.90 base unit price. The first line stayed identical after the second addition. All 12 public menu prices matched before and after the additions in both the API and Chrome.

## Summary

Passed: 3 | Failed: 0 | Blocked: 0

**Final Status** — PASS
