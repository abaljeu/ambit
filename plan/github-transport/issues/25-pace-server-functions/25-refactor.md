Check: pass

# 25 — Pace server functions

Ticket: [25 — Pace server functions](../25-pace-server-functions.md)

Review: [25 — Pace server functions review](25-review.md)

Spec: [github-transport spec](../../spec.md)

Arch: [github-transport architecture](../../arch.md)

Code commits: `a19fecb3`, `bb1cd428`. `origin/staging` is the merge base.

## 1. Entry list

- **pacedEntries.** `pacedEntries` in `src/Server/WorkspaceDavPath.fs` conses `here` and each deeper entry onto a newest-first list. `forwardEntries` reverses that list once when `walkIncluded` returns. The binding is 10 lines (230–239).
- **IncludedWalk.** `IncludedWalk` holds `workspaceRoot`, `included`, and `depth`. `ListedNode` holds `relative`, `fullPath`, and `isCollection`.
- **appendIncluded.** `appendIncluded` takes `IncludedWalk`, the newest-first list, and `ListedNode`. The binding is 20 lines (269–288). `walkIncluded` is 24 lines (245–268).

## 2. Change chunks

- **postChunks.** `GraphOnlyChangePost.postChunks` in `src/Server/GraphOnlyChangePost.fs` posts each chunk and returns `Async<Result<unit, string>>`. The post result is `Result<'posted, string>`. The binding is 15 lines (16–30).
- **postChangeOrders.** `postChangeOrders` in `src/Server/LazyLoadReconciliationServer.fs` calls `postChunks` with command name `Parse`. The wrapper paces after each accepted post. The binding is 14 lines (192–205).

## 3. Files

- **WorkspaceDavPath.** `src/Server/WorkspaceDavPath.fs` resolves a path and walks included entries. The file is 319 lines. `tryValidatePath` lives here. `tests/Server.Tests/WorkspaceWebDavTests.fs` calls `WorkspaceDavPath.tryValidatePath`.
- **WorkspaceDavMethods.** `src/Server/WorkspaceDavMethods.fs` handles PROPFIND, GET, PUT, MKCOL, prepare, and finish. The file is 251 lines.
- **WorkspaceWebDav.** `src/Server/WorkspaceWebDav.fs` maps the routes. The file is 286 lines. `registerRoutes` stays on this module.
- **grantResult.** `resourceToken`, `grantRejection`, and `issuedCapability` hold the grant checks. `grantResult` is 32 lines (109–140). The success path still issues one capability.

## 4. Left in place

- **Scope report.** `plan/github-transport/reports/25-pace-server-functions-scope.md` stays at the path the build wrote. Reports are write-once.
- **Later walks.** [34 — Pace the daily save walk and AI extract pack write](../34-pace-daily-save-and-ai-extract-pack.md) owns `DailyGitSave.walk` and `AiExtractPack.writePresent`.
- **startPacedParse.** `ParseThread.startPacedParse` keeps that name. The ticket leaves the name unstated.
- **Loop waits.** ``parse loop paces between two ids`` and ``persist loop paces between two jobs`` keep `ManualResetEventSlim.Wait` of 2 seconds. That wait bounds the background loop.
- **Trial note.** The document step owns a status line for the 2026-10-10 trial-order note in `plan/github-transport/project.md`.

## 5. Suite

- **Command.** `scripts/agent-test.sh --full` printed `5419` and `/tmp/ambit-full-suite-20261203-203159.log`. `bash scripts/check-test.sh 5419` printed `DONE`. The log ends `full suite finished`.
- **Server.** `tests/Server.Tests` passed 803, skipped 1, failed 0, total 804. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** `tests/Shared.Tests` passed 1948, skipped 4, failed 0, total 1952. The skips are

  - ``reuses existing owned path without duplicating``
  - ``planServerFilePresentOps transitions only matching absent files``
  - ``listForPush without git still returns walk``
  - ``recover silently drops a stale Replace and freezes the parent's children empty``

## 6. Scan

- **Standards scan.** `python3 scripts/standards-scan.py --diff origin/staging` exits 0.
