Check: pass

# 13 — Program version in the error log

## 1. Current

[[../../../../../doc/current/error-log.md]]

[x] `START` names `Main.configureApplication` and `BuildInfo.programVersion`.
[x] One `START` line is written when the data directory resolves.
[x] The detail is `BuildInfo.programVersion`.
[x] A published Server writes the git commit stamped at publish.

## 2. User

`doc/user` keeps its operating pages.

## 3. Found elsewhere

[[../../../../../src/Client/BuildInfo.fs]]

[x] `Gambol.Client.BuildInfo` carries `[<RequireQualifiedAccess>]`.
[x] `buildNumber` stays `dev`.
