# Cursor IDE Slowness & Crash Evidence (2026-11-20)

Read-only diagnostic findings from Cursor logs, Crashpad, Windows Error Reporting, and local storage.

## 1. Crashes

- **Crashpad:** `C:\Users\Windows 8\AppData\Roaming\Cursor\Crashpad\reports` and `attachments` are both empty (no Cursor crash dumps).
- **Cursor logs (`main.log` across all sessions):** Zero `render-process-gone`, `child-process-gone`, `OOM`, or `crashed` entries.
- **Session restart on 2026-11-20:** Session `20261120T065507` logged extension hosts exiting with code `0` at `08:56:46–08:57:00`, a file watcher shutdown (watched path deleted), a ~15s renderer block, and missed `ptyHost` heartbeats before a new session (`20261120T085832`) started at `08:58:32`.
- **Windows Error Reporting (last 21 days):**
  - `2026-11-18 17:53`: `RADAR_PRE_LEAK_64` for `Cursor.exe` 3.29.9 (Windows flagging high memory growth).
  - `2026-10-30 22:11`: `AppHangTransient` for `Cursor.exe` 3.25.9.
  - `2026-11-13`: `NuGet.Mcp.Server.exe` crashes (from Visual Studio, not Cursor).
- **Local CrashDumps (`%LOCALAPPDATA%\CrashDumps`):** No `Cursor.exe` dumps (only `NuGet.Mcp.Server.exe`, `rundll32.exe`, `dotnet.exe`, `logioptionsplus_agent.exe`, `feedback.exe`).

**Summary:** Logs record hangs and restarts, not crash exits.

## 2. Freezes & Slowness

### Extension host unresponsive events
354 `Extension host ... is unresponsive` lines across `renderer.log` files:

| Role | Count |
| --- | ---: |
| `user` | 273 |
| `agent-exec` | 47 |
| `retrieval` | 13 |
| `always-local` | 8 |

- ~268 of the 354 occurred in session `20261112T091259\window1\renderer.log`.
- In today's `20261120T065507` session: `user` host (pid 32128) went unresponsive at `06:55:42`, `06:55:48`, `06:56:41`, and `08:56:05`; `agent-exec` (pid 27984) at `08:57:26` and `08:57:36`; MCP process took 29s to become ready.

### UI-thread blocks (`[RendererPing]`)
3 recorded ~15-second blocks (no JS stack traces logged):

- `2026-11-13 22:39:35` — window 1 (pid 21428), ~15,031 ms
- `2026-11-15 09:09:45` — window 1 (pid 21428), ~15,031 ms
- `2026-11-20 08:57:13` — window 2 (pid 19472), ~15,035 ms

### Terminal host (`ptyHost`) heartbeat misses
99+ `No ptyHost heartbeat after 6 seconds` warnings across `main.log` files:

- Clusters at `2026-11-12 09:14–09:16`, `2026-11-12 20:42`, `2026-11-15 09:10–09:12`, and `2026-11-20 08:57–08:58`.
- Also occurred in the current session (`20261120T085832`) at `09:11:42` and `09:11:55`.
- Timestamps align with the extension-host unresponsive bursts, pointing to system-wide stalls rather than terminal-only issues.

## 3. Resource, Bloat & Conflict Facts

- **11 GB global state database:**
  - `C:\Users\Windows 8\AppData\Roaming\Cursor\User\globalStorage\state.vscdb` is **11,030,228,992 bytes (~11.03 GB)** with an active 24 MB `-wal` file.
  - `state.vscdb.backup` (dated `2026-05-20`) is **1.07 GB** (~10× growth since May).
  - None of the 74 per-workspace `state.vscdb` files in `User\workspaceStorage` exceeds 100 MB.
- **Memory & commit pressure (at measurement time):**
  - System RAM: **15.84 GB total**, **3.17 GB free**, **27.46 GB committed** (heavy paging).
  - `Cursor.exe`: 21 processes totaling **~3.9 GB** working set (largest single process: 651 MB).
  - Ionide `fsautocomplete` (`dotnet.exe`): **401 MB** working set.
- **Duplicate C# extensions colliding:**
  - `[muhammad-sammy.csharp]: Cannot register 'dotnet.server.crashDumpPath'. This property is already registered.` on every startup, colliding with `anysphere.csharp`.
  - `command 'csharp.listProcess' already exists` logged in `exthost.log`.
- **Ionide / F# errors during hang burst:**
  - `Could not find getDeclarations`, `No check results found`, and `Couldn't find ...EventLog.fs in LoadedProjects` logged on `2026-11-12 09:14:25–09:14:33` during the first hang burst.
  - `TypeError: Cannot read properties of undefined (reading 'subscriptions')` followed by `Channel has been closed` on `2026-11-12 16:31`, `2026-11-12 20:41`, and `2026-11-13 17:09`.
- **Large log folders (disk bloat, not proven cause of hangs):**
  - `20261112T091259` (128 MB), `20261107T233002` (43 MB), `20261106T083413` (33 MB) — filled mainly by `cursor.requestTraces.log` (up to 22.9 MB) and rotated 5.24 MB `Cursor Structured Logs.*.log` debug traces.
- **Config noted (not proven to cause hangs):**
  - `settings.json` enables Perforce with `activationMode: always` (`eight:1666`), `editOnFileSave`, `editOnFileModified`, `addOnFileCreate`, `deleteOnFileDelete`, `bottleneck.maxConcurrent: 50`.
  - `.cursor\mcp.json` defines only `sagefs` (`sagefs.exe mcp`).

## 4. Evidence-Backed Next Steps

1. **Inspect or shrink the 11 GB `state.vscdb`.** Close Cursor, back up `state.vscdb`, then either inspect which keys hold the 11 GB (to prune selectively) or delete/reset it (note: deleting it clears global chat history).
2. **Remove one of the two C# extensions.** Uninstall either `muhammad-sammy.csharp` or `anysphere.csharp` to eliminate startup registration conflicts.
3. **Reduce memory commit pressure.** With 27.46 GB committed on 15.84 GB RAM and a `RADAR_PRE_LEAK_64` warning on `Cursor.exe`, keep fewer Cursor windows/apps open.
4. **Isolate Ionide if `user` extension-host stalls continue.** Test a session with Ionide disabled to see if the `user` extension-host unresponsive bursts stop.
5. **Optionally clear old log folders** (`20261112T091259`, `20261107T233002`, `20261106T083413`) to reclaim ~200 MB of disk space.
