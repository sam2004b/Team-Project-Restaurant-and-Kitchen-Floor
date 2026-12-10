# S4-US17-T06 — QA Testing

**Date** — 01/12/2026

**Tester** — Shaik

**Environment** — Recorded QA setup — isolated Docker Compose, PostgreSQL 16.11, ASP.NET Core 8, Python 3 HTTP client 

**Branch** — `develop` (

**Commit** — `82dfb6dac82a66bd893901fbabd6ea591a648694`

## Scope

Administrator preparation-time report for individual dishes, including completed dishes, separate dishes in one order, dishes still preparing, and inconsistent timestamps.

## Tests

- TC-01 — Carbonara started at 12:00 and was ready at 12:08. The report showed 8 minutes — **PASS**
- TC-02 — The report entries matched both dish IDs in the same order. Dish A (12:00–12:08) showed 8 minutes and dish B (12:03–12:15) showed 12 minutes — **PASS**
- TC-03 — A dish with a Preparing timestamp and no Ready timestamp showed as in progress with no completed duration — **PASS**
- TC-04 — The report flagged Preparing at 12:08 and Ready at 12:00 as inconsistent and showed no valid positive duration — **PASS**

## Result

**4 PASS, 0 FAIL, 0 BLOCKED.**
