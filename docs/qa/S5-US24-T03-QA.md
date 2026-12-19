# S5-US24-T03 — QA Testing

**Date** — 2026-12-17 (Asia/Tomsk)

**Tester** — Shaik

**Environment** — Local macOS (arm64), isolated Docker Compose PostgreSQL 16, ASP.NET Core 8, React and headless Chrome 159.

**Branch** — `develop`

**Commit** — `f6e850a79aad7e8290e3910b1191a75befa15821`

## Scope

Upgrade a pre-migration database and verify that every restaurant–dish pair has exactly one active Hot station. Exercise administrator menu editing, station validation during dish creation, and waiter order adds.

## Tests

Results reflect the requester’s manual recheck. The environment, branch, and commit above identify the original automated run.

- TC-01 — Migration backfill and station integrity — **PASS**
- TC-02 — Menu edit and invalid station changes — **PASS**
- TC-03 — New dish requires one valid station — **PASS**
- TC-04 — Order add with valid, missing, and inactive stations — **PASS**

## Summary

Passed: 4 | Failed: 0 | Blocked: 0

**Final Status** — PASS
