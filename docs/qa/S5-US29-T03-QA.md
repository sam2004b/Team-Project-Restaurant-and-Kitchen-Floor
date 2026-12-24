# S5-US29-T03 — QA Testing

**Date** — 2026-12-24 (Asia/Tomsk)

**Tester** — Shaik

**Environment** — Unspecified for the recheck

**Branch** — Unspecified for the recheck

**Commit** — Unspecified for the recheck

## Scope

Verify server-side lunch price selection at restaurant-local weekday and time boundaries, order-line price snapshots for dine-in and takeaway, client price tampering rejection, and the prices shown in the waiter UI.

## Tests

The requester confirmed that all five cases passed on recheck.

- TC-01 — Restaurant-local weekday and time boundaries — **PASS**
- TC-02 — Missing and invalid restaurant time zones — **PASS**
- TC-03 — Price snapshots across edits, rule changes and kitchen submission — **PASS**
- TC-04 — Client price and timestamp override prevention and request rejection — **PASS**
- TC-05 — Waiter UI displays server-selected prices and subtotal — **PASS**

## Summary

Passed: 5 | Failed: 0 | Blocked: 0

**Final Status** — PASS
