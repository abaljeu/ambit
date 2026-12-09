# 09 — Error log remaining uses

Ticket: [09 — Error log remaining uses](../09-error-log-remaining-uses.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [09 — Error log remaining uses](09-review.md)

Check: pass

## 1. Change

[x] `DatabaseSetup.alignDocuments` is the one comparison: normalized outlines, then event ids.
[x] `DatabaseSetup.compareDocuments` runs that comparison and writes the outline mismatch to stderr.
[x] `DatabaseSetup.documentStatesMatch` returns the bool from that comparison.
[x] `DatabaseSetup.validateAmbNetworkAgainstDb` logs the pre-rebuild alignment from that same comparison.
[x] An outline difference still writes `gambol-outline-left.txt`, `gambol-outline-right.txt`, and the two `eprintfn` lines.
[x] `RouteRegistration.recordRouteRegistrationFailure` takes one `ex.ToString()` for the log entry and for `registerStartupError`.
[x] `RouteRegistration.registerRunningPersistence` keeps a blank line before it, matching the other functions in that module.

## 2. Hard finding

[x] [09 — Scope](../../reports/09-error-log-remaining-uses-scope.md) links the ticket once, in the title.
[x] `09-build.md` lists the five earlier kinds.
[x] [09 — Route registration scope](reports/09-route-registration-scope.md) lists the three stop lines.

## 3. Suite

[x] `bash scripts/check-test.sh 3475` printed `DONE` and `/tmp/ambit-full-suite-20261206-184530.log`.
[x] Server passed 807, failed 0, skipped 1, total 808.
[x] The Server skip is ``Change.upload structure persistence preserves existing file mtime``.
[x] Shared passed 1948, failed 0, skipped 4, total 1952.

The Shared skips are

- ``reuses existing owned path without duplicating``
- ``planServerFilePresentOps transitions only matching absent files``
- ``listForPush without git still returns walk``
- ``recover silently drops a stale Replace and freezes the parent's children empty``

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] The measure block lists each new binding at 40 lines or under.
[x] `RouteRegistration.registerRunningPersistence` is 22 lines.
