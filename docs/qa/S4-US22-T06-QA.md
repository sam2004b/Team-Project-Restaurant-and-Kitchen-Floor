# S4-US22-T06 — QA Testing

**Date** — 9 December 2026

**Environment** — Local Docker Compose project `s4us22t06qa`, ASP.NET Core 8 Development API, React/Nginx, PostgreSQL 16.11, and Chrome 158.

**Branch** — `develop`

**Commit** — `b33c1a10f530f00a25001f0de4736af156bed161`

## Scope

Tested Sales and Daily Reports as a Bistro 21 administrator, plus access denial as a waiter.

## Tests

- TC-01 — **Pass**. Carbonara (20) ranked above Vegetable Soup (12) in the UI and API.
- TC-02 — **Pass**. Five cancelled portions left Carbonara at 20 and Soup at 12.
- TC-03 — **Pass**. Both dishes showed 20 portions and rank 1.
- TC-04 — **Pass**. No paid sales showed an empty state and zero dish rows.
- TC-05 — **Pass**. All three administrator report options opened. The API catalog returned HTTP 200.
- TC-06 — **Pass**. Both report URLs redirected the waiter to `/waiter/orders`. All five API calls returned empty HTTP 403 responses.
- TC-07 — **Pass**. Both reports showed zero orders and empty revenue without errors. Sales showed zero dish rows.
- TC-08 — **Pass**. Daily and Sales both showed 1,500 RUB on 10 October.
- TC-09 — **Pass**. The combined report showed 2,000 RUB and 10 Carbonara portions.
- TC-10 — **Pass**. Unpaid (400 RUB, 4 Carbonara) and cancelled (300 RUB, 3 Soup) orders left 2,000 RUB and Carbonara 10.
- TC-11 — **Pass**. Filtering to 10 October returned 600 RUB and Carbonara 3. The 700 RUB and Soup 7 appeared only on 11 October.
- TC-12 — **Pass**. Combined revenue matched the daily sum (1,500 + 1,000 = 2,500 RUB). Both dish reports showed Carbonara 10 and Soup 5.

## Result

**12 Pass, 0 Fail, 0 Blocked, 0 Not run.**

All 12 linked acceptance checks passed.
