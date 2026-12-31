# Want nodes for hits

Category: Capability

See Also:

[Search](search.md)
[Search Actor](search-actor.md)
[HTTP contract](http-contract.md)

A Find or Move server reply includes the found Nodes on the Want answer `nodes` list together with each returned Node's child-id list on `childMap`.

## Sources

[ResidentProjection](../../src/Shared/ResidentProjection.fs) — `wantAnswer`, `visibleClosureGraph`, and `installWantAnswer`
[SearchPicture](../../src/Shared/SearchPicture.fs) — `CarriedWant`, `encodeReplyWithWantAnswer`, and `decodeCarriedWant`

## Job

[x] A server reply with Find results includes the found Nodes as Want-fulfillment.
[x] Move Selected uses that same reply.
[x] Hit Headers ride the existing Want answer `nodes` list.
[x] Ancestor Headers ride that same list.
[x] Each returned hit and ancestor Node carries its child-id list on `childMap`, keeping every installed Node `Loaded`.
[x] There is no new package.

## Data

[x] A hit Node is Resident and `Loaded` after install.
[x] Uncached Children referenced by an installed `childMap` list stay `Absent` until a later Want or reply supplies them.

## Interface

[x] The result's Nodes and child-id lists are encoded on `nodes` and `childMap` via `SearchPicture.CarriedWant`.
[x] [Browser](browser.md) installs that Want answer through `ResidentProjection.installWantAnswer`.
[x] Ordinary Want edges stay `childMap`.
[x] `BootCache.truncationGraph` calls `ResidentProjection.visibleClosureGraph`, keeping every Resident Node `Loaded` after truncation.

## Uses

[x] Post-Event and Poll carry the Want answer.
[x] The search reply uses that same `nodes` plus `childMap` carrier.

## Explanation

Pairing every carried Header with its `childMap` child-id list keeps search replies and boot cache truncation from introducing `Unloaded` Resident Nodes while leaving uncached descendants `Absent` on `childMap`.
