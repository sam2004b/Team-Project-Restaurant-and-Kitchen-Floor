# S5-US23-T03 — QA Testing

**Date** — 16/12/2026

**Tester** — Shaik

**Environment** — Local macOS with Docker Compose and isolated PostgreSQL.

**Branch** — `develop`

**Commit** — `e2b298edef9dec673611b25c349e1e9d086c6e69`

## Scope

Station lifecycle, permissions, duplicate names, invalid data and restaurant boundaries.

## Tests

- TC-01 — Station lifecycle — **PASS**. Created, listed, viewed, renamed, and deactivated a station. A fresh API session and a browser reload confirmed persistence. Repeated deactivation succeeded and hard deletion returned `405`.
- TC-02 — Permissions — **PASS**. Restaurant administrators could manage stations. All five API operations returned `401` without valid authentication and `403` for waiter, chef, reception manager, and platform administrator sessions. The UI redirected signed-out users and waiters.
- TC-03 — Duplicate names — **PASS**. Duplicate creates and conflicting renames returned `409`. Case and surrounding whitespace did not bypass uniqueness, and inactive names remained reserved.
- TC-04 — Invalid data — **PASS**. Create and rename returned `400` for missing, null, empty, whitespace-only, numeric, overlong, and control-character names. A 100-character name was accepted. Rejected requests left the station list unchanged.
- TC-05 — Restaurant boundaries — **PASS**. Each restaurant could use the same name and list only its own stations. Foreign restaurant routes returned `403`, and foreign station IDs under the caller’s own route returned `404`. The station records remained unchanged after rejected requests.

## Summary

Passed: 5 | Failed: 0 | Blocked: 0

**Final Status** — PASS
