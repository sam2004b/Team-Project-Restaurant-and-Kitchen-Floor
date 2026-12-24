# S5-US30-T03 — QA Testing

**Date** — 2026-12-24 (Asia/Tomsk)

**Tester** — Shaik

**Verification** — The requester confirmed that all five cases passed. The recheck environment, branch, and commit were unspecified.

**Fixture comparison** — Local PostgreSQL with an Asia/Tomsk restaurant. Compared baseline `da59c8a16580611f0943a01cc3c1388da80c1b81` with `develop` at `e32dddd42e889f24b8c71f40548963021e5a70af`.

## Scope

Verified that menu price changes preserve historical totals and that payment, refund, void, and reporting use recorded order prices.

## Tests

- TC-01 — Historical order totals and bill reprints — **PASS**
  - The before and after fixtures retained RUB 19.80 for the dine-in bill and RUB 15.75 for the takeaway bill, with the original unit prices and quantities.
- TC-02 — Payments against recorded order prices — **PASS**
  - The before and after payment fixtures both settled a RUB 10.50 bill based on the recorded RUB 5.25 unit price.
- TC-03 — Refund regression against recorded order prices — **PASS**
- TC-04 — Payment void and order cancellation regression — **PASS**
- TC-05 — Daily and sales reporting totals — **PASS**
  - The before and after reporting fixtures both showed two orders, RUB 33.05 in net revenue, and five units with RUB 35.55 in gross dish sales.

## Summary

Passed: 5 | Failed: 0 | Blocked: 0

**Final Status** — PASS
