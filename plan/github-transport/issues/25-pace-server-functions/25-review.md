# 25 — Pace server functions

Ticket: [[../25-pace-server-functions.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

## 1. Standards

- **Hard** — `src/Server/WorkspaceWebDav.fs` is 814 lines. `.agents/rules/fsharp-source.md` sets 800 lines or less per file. `python3 scripts/standards-scan.py --diff origin/staging` reports `FILE 794->814`.
- **Hard** — `pacedEntries` returns `Ok(soFar @ (here :: deeper))` from the child fold in `appendIncluded`. `.agents/rules/fsharp-source.md` forbids a per-item `@` rebuild of the list.
- **Hard** — `plan/github-transport/reports/25-pace-server-functions-scope.md` lines 155, 157, and 159. The scan reports `BARE_ID` where a build line is named by number alone. `.agents/rules/refer-by-name.md` requires the name with the number.
- **Hard** — That scope file is under `plan/github-transport/reports/`. `plan/context/ticket-rules.md` sends an extra report to `issues/<nn>-<name>/reports/`. A step writes no outcome to `plan/*/reports/`.
- **Judgement** — Duplicated Code. `postChangeOrders` repeats the chunk loop in `GraphOnlyChangePost.postChunks`. Source: [[../../context/SMELLS.md]]. Quote: `let event = GraphOnlyChangePost.mint "Parse" chunk` then `match! listed.postGraphOnly event with` then `return! go rest`.
- **Judgement** — Argument Count. `appendIncluded` takes `workspaceRoot`, `included`, `d`, `soFar`, and `(cRel, cFull, cColl)`. Source: [[../../context/SMELLS.md]]. Quote: `and private appendIncluded (workspaceRoot: string) (included: Set<string>) (d: Depth) (soFar: Entry list) (cRel: string, cFull: string, cColl: bool)`.

## 2. Spec

- **Partial** — Other hot loops. `DailyGitSave.walk` in `src/Server/DailyGitSave.fs` commits one repo root, then the next, in one turn. `AiExtractPack.writePresent` in `src/Server/AiExtractPack.fs` writes one child, then the next, in one turn. The build line requires the same slice and sleep. The diff already changes 8 source files, the cap in [[../../context/size-limit.md]].
- **Unnamed** — `ParseThread.startPacedParse` is a new public function in `src/Server/ParseThread.fs`. The ticket and [[../../spec.md]] leave that name unstated.

## 3. Arch

- No findings.

## 4. Tests

- ``parse loop paces between two ids`` in `tests/Server.Tests/ParseThreadLoadTests.fs` checks the marks `parse`, `pace`, `parse`, `pace`.
- ``persist loop paces between two jobs`` in `tests/Server.Tests/PersistThreadTests.fs` checks the marks `job`, `pace`, `job`, `pace`.
- ``post-pull paces between two Change orders`` in `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` checks a `pace` mark between two Change posts.
- ``requeueOnUnparsed stays false`` checks `ParseThread.requeueOnUnparsed`.
- `scripts/check-test.sh 2926` prints `DONE` and `/tmp/ambit-full-suite-20261203-193010.log`. The log shows Server passed 803, failed 0, skipped 1, total 804. Shared passed 1948, failed 0, skipped 4, total 1952.
- The parse test and the persist test call `ManualResetEventSlim.Wait` with a 2 second limit. [[../../../.agents/skills/tdd/SKILL.md]] allows a timeout only when the spec names that time.

## 5. Miss

- **Partial** — Other hot loops. `DailyGitSave.walk` and `AiExtractPack.writePresent` still run in one turn.

## 6. Found elsewhere
"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** The 2026-10-10 trial-order note in `plan/github-transport/project.md` names [25 — Pace server functions](../25-pace-server-functions.md) and states no status.
- **Fix.** Add a present note that the ticket is `coded` and blocked by nothing.
- **Accepted.** The note matches the ticket once that present line exists.

- **Problem.** `DailyGitSave.walk` and `AiExtractPack.writePresent` stay one turn. The source-file count is 8.
- **Fix.** Pace both with `ServerRunRegistry.afterSlice` in a later ticket when a field run shows they burn the short window.
- **Rejected.** The Other hot loops line already requires the sleep. [27 — Field test the Load trial sequence](../27-field-test-the-load-trial-sequence.md) comes after this ticket.
