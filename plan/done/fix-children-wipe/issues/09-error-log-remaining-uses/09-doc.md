Check: pass

# 09 — Error log remaining uses

## 1. Current

[[../../../../../doc/current/error-log.md]]

[x] `LOAD-FALLBACK` includes the fallback reason.
[x] `EVENT-DECODE-DROP` includes `firstEventId`, `lastEventId`, and the first decode error.
[x] `RECOVER-INVALID` includes `firstEventId`, `lastEventId`, and the first invalid reason.
[x] `STARTUP-SWEEP-FAILURE` records a startup sweep failure.
[x] `OUTLINE-MISMATCH` records a file and database outline mismatch.
[x] `ROUTE-REGISTRATION-FAILURE` records a composition exception.
[x] `PROJECTION-REPAIR` and `DB-CONNECTION-FALLBACK` are on that page.
[x] The projection-repair line, the file-store fallback line, and an outline difference still print with `eprintfn`.

[[../../../../../doc/current/architecture.md]]

[x] Capabilities names Error log.

[[../../../../../doc/current/persistence-model.md]]

[x] See Also names Error log.

[[../../../../../doc/current/db-agents.md]]

[x] See Also names Error log.

[[../../../../../doc/index.md]]

[x] The feature index names Error log.

## 2. User

`doc/user` keeps its operating pages.

## 3. Found elsewhere

[[../../project.md]]

[x] Stage is `build`. Updated is 2026-12-06.
[x] The issues table records 10 — Fixed history window at startup as `cancelled`.
[x] The issues table records 12 — Read errors.log beside a live writer as `coded`.

[[../../../../index.md]]

[x] Next ticket is empty.
[x] Can start? is empty.

[[../../../../../src/Server/DatabaseSetup.fs]]

[x] The `resolveConnectionString` comment occupies more than one line. Each line is 100 characters or fewer.

[[../10-fixed-history-window-at-startup.md]]

[x] Status of 10 — Fixed history window at startup is `cancelled`.
