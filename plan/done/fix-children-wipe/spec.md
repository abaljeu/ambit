# Unlimited event history

Revises [10 — Fixed history window at startup](issues/10-fixed-history-window-at-startup.md) per project Decision 10.

## 1. User stories

1. **All history kept** — As the Server, I want the database to keep every event, so that history has no fixed length.
2. **No history at startup** — As the Server, I want to start without loading the event history into memory, so that startup does not depend on how long the history is.
3. **Old client catches up** — As a Browser on an old version, I want to poll "pull from N" and receive every change since N, so that I catch up to the server state however far behind I am.
4. **Read on demand** — As the Server, I want to read events from the database when the ones requested are not in my in-memory hot window, so that any history need is served without holding all events in memory.
