# bot-channel

Stage: build
Summary: Ambit is a Slack-like direct-message channel to Grok Bots. Oneshot library [24 — CloudAgents Grok Bot oneshot stream](../llm-connector/issues/24-cloudagents-grokbot-oneshot.md) plus Actor wiring [05 — Run Agent Actor Grok Bot oneshot](issues/05-run-agent-grokbot-oneshot.md), [06 — Wake response URL](issues/06-wake-response-url.md), and [08 — gbot keep-open listening](issues/08-gbot-keep-open-listening.md) are `done`. 2026-11-30 spec revision: the outbound wake is a small initial send (focus and context nodes plus poll ids) and invites Poll for the rest, with Query Scripts so the receiver does not hand-assemble raw Poll results. Frontier is that revised spec, then eventual [01 — CoreActorPool sessionId + deliver + commandId exclusivity](issues/01-coreactorpool-sessionid-deliver.md)–[03 — gbot Run Agent: wake + inbox → Focus stream](issues/03-gbot-wake-inbox-focus.md).
Updated: 2026-11-30
Started: 2026-09-25
Actual: 8h 45m

## Objective

Make Ambit the durable messaging surface for talking to Grok Bots. Cognition stays in Ambit’s folding UI. Git/Origin stays the shared backend for files and docs. First slice: `?ai gbot` wakes via `GrokBotRunner` and streams Focus through the same FocusXmlStream fold as cursor. Eventual: bots deliver text into a live Actor via `pool.deliver(sessionId)`. Destination remains a keep-alive chat wire.

## Epic home

- [plan/roadmap/epics/operate-connected-channels.md](../roadmap/epics/operate-connected-channels.md) — Chapter [plan/roadmap/epics/chapters/ambit-as-bot-dm-channel.md](../roadmap/epics/chapters/ambit-as-bot-dm-channel.md)
- Cross-cut: [plan/transport-layer/map.md](../transport-layer/map.md)
- Related: [plan/llm-connector/project.md](../llm-connector/project.md) owns cursor `?ai` / CloudAgents; gbot shares Run Agent Actor module helpers but is a separate function

## Out of scope (this Project)

- Slack as document or store of record
- MCP wrap of reply/query verbs
- Replacing CloudAgents job runner
- Persistent secrets product design beyond first-slice User Secrets `grokbot:*`
- Subsequent outbound wakes while a session is live (later ticket; destination keep-alive)
- Fuller-channel `kind: close` / close-notify (later; oneshot Done is empty `text` on deliver)
- Memory policy (clean vs continue chat context)
- Admiral webhook hub implementation (`ambit-inbound-hub`)
- Implementing eventual [01 — CoreActorPool sessionId + deliver + commandId exclusivity](issues/01-coreactorpool-sessionid-deliver.md)–[03 — gbot Run Agent: wake + inbox → Focus stream](issues/03-gbot-wake-inbox-focus.md) in the oneshot slice

## Decisions

Alan, 2026-11-30:

1. **Truncation is real.** The outbound wake body is truncated downstream of Ambit. One observed cut was at exactly 4000 characters before JSON escape; another was around 2550 characters. Ambit itself has no cap. The JSON fields after the extract text, `responseUrl` and `payload`, are lost when the body is cut. A raw-capture test will not run.
2. **Small wake, then Poll.** The wake webhook sends only a small initial message: the focus node and the context nodes. It invites the receiver to Poll for the rest. This is more involved than a single ticket. This amend is a revised spec only; build tickets come later.
3. **Like the initial client-state send.** The initial wake is like the initial client-state send. The wake includes the ids to be polled for. Closely-followed, simplified shape is decision 13.

Alan, 2026-11-30, follow-up:

4. **Poll auth is the existing shared secret.** The receiver’s Poll is authenticated with the secret Grok Bot already holds. No new credential is introduced.
5. **The initial message carries the ids to be polled for.**
6. **Existing reply path remains.** `responseUrl` still points at `POST /ambit/actors/deliver`, and `payload` remains in effect.
7. **Query Scripts.** Design Query Scripts so a request is easy for the receiving bot to make, and the results are pulled together for easy understanding. The receiver does not hand-assemble raw Poll results.

Alan, 2026-11-30, second follow-up:

8. **Query Scripts run on the receiving bot.** They run on Grok Bot’s side, calling Poll and assembling the result. They are not a server endpoint.
9. **A query names ids, one level at a time.** No depth or ancestor options.
10. **Result format is a structured XML outline with ids.**
11. **No fixed size limit on the initial message.** It carries just the focus and context nodes, plus the ids.
12. **Poll cursor is the snapshot event id.** The initial message includes the event id of its snapshot as the Poll cursor.

Alan, 2026-11-30, final follow-up:

13. **Initial send follows the client-state send closely.** It is simplified where that makes things easy for the receiver.
14. **Query Scripts are a new kind of client.** They use Poll and Want, as clients do, like any other client, from Grok Bot’s side.

There are no remaining open questions for this spec revision. The decisions are in this section and in [spec.md](spec.md).

## Notes

- 2026-11-30 — Final follow-up: the initial send follows the client-state send closely, simplified where that makes things easy for the receiver. Query Scripts are a new kind of client: they use Poll and Want, as clients do, like any other client, from Grok Bot’s side. No open questions remain for this spec revision. No new build tickets in this amend. Stage stays `build`.
- 2026-11-30 — Second follow-up: Query Scripts run on Grok Bot’s side, calling Poll and assembling a structured XML outline with ids; a query names ids one level at a time (no depth or ancestor options). No fixed size limit on the initial message; it carries just the focus and context nodes plus the ids, and includes the snapshot event id as the Poll cursor. Remaining open at that lock: exact initial-send shape, and how Query Scripts relate to existing Poll and Want. No new build tickets in this amend. Stage stays `build`.
- 2026-11-30 — Follow-up lock: Poll auth is the existing shared secret (no new credential); the initial message carries the ids to be polled for; `responseUrl` and `payload` remain in effect on the existing deliver reply path. New direction: Query Scripts, so a request is easy and results are pulled together for easy understanding. Remaining open at that lock: exact initial-send shape, which cursor, size-limit target, and the Query Scripts questions in the spec, sections 6 and 7. No new build tickets in this amend. Stage stays `build`.
- 2026-11-30 — Alan lock: treat wake truncation as real; no raw-capture test. Revised spec is Wake-then-Poll: a small first send (focus node and context nodes, plus the ids to be polled for), like the initial client-state send, and the receiver Polls for the rest. Remaining open at that lock: exact shape, which cursor, and size-limit target in the spec, section 6, Open questions. No new build tickets in this amend. Stage stays `build`.
- 2026-09-27 — [07 — Proxy forward inbound secret](issues/07-proxy-forward-inbound-secret.md) Status `suspended`. Hub already delivers via raw Azure `*.azurewebsites.net`; custom-domain POSTs through cPanel `proxy.php` strip `X-Ambit-Inbound-Secret` and get 401. Alan said the azurewebsites.net workaround is fine for now. Optional, not frontier. Stage stays `build`.
- 2026-09-26 — [08 — gbot keep-open listening](issues/08-gbot-keep-open-listening.md) Status `done`. Alan accepted; squash-landed. Empty-text Done flushes and keeps listening. Same `sessionId` stays live. Stage stays `build`.
- 2026-09-25 — Coded [08 — gbot keep-open listening](issues/08-gbot-keep-open-listening.md): empty-text `RunFinished` flushes and keeps `streamUntilComplete` listening. Same `sessionId` stays live. Status `coded`. Stage stays `build`.
- 2026-09-25 — Filed [08 — gbot keep-open listening](issues/08-gbot-keep-open-listening.md): after first reply, empty-text Done does not Finish; same `sessionId` stays live. Status `defined`. Stage stays `build`.
- 2026-09-25 — Optional [07 — Proxy forward inbound secret](issues/07-proxy-forward-inbound-secret.md) for cPanel proxy allowlist (`X-Ambit-Inbound-Secret`). Hub uses `azurewebsites.net` meantime. Stage stays `build`.
- 2026-09-25 — [06 — Wake response URL](issues/06-wake-response-url.md) Status `done`. Alan accepted; squash-landed. Wake JSON carries absolute `responseUrl` (`{origin}/ambit/actors/deliver`). Origin from `PublicAssetBase` when set, else `https://collaborative-systems.org`. Stage stays `build`.
- 2026-09-25 — Coded [06 — Wake response URL](issues/06-wake-response-url.md): outbound wake JSON carries absolute `responseUrl` (`{origin}/ambit/actors/deliver`). Origin from `PublicAssetBase` when set, else `https://collaborative-systems.org`. Library stays settings-blind. Status `coded`. Stage stays `build`.
- 2026-09-25 — Alan lock: remap [06 — Wake response URL](issues/06-wake-response-url.md) to outbound wake `responseUrl` (absolute `/ambit/actors/deliver`) so oneshot `?ai gbot` replies work when Ambit runs on Azure. Prior research ticket **06 — Done seam for response concluded** is superseded. Empty `text` on deliver is the live oneshot Done terminus. Do not put `InboundSecret` on the wake body. Do not expand [03 — gbot Run Agent: wake + inbox → Focus stream](issues/03-gbot-wake-inbox-focus.md). Definition of done: Azure `?ai gbot` → grokbot can POST deliver → Focus nodes via `/deliver` → CloudAgents grokbot handlers → Actor Changes. Hub POST is an ops dependency. Stage stays `build`.
- 2026-09-25 — Coded [25 — Grok Bot wake auth Bearer](../llm-connector/issues/25-grokbot-wake-auth-bearer.md): wake auth is `Authorization: Bearer {WakeSecret}`. Status `coded`. Stage stays `build`.
- 2026-09-25 — Filed [25 — Grok Bot wake auth Bearer](../llm-connector/issues/25-grokbot-wake-auth-bearer.md): wake auth is `Authorization: Bearer {WakeSecret}`. Hub header Unsettled is settled. Status `defined`. Stage stays `build`.
- 2026-09-25 — Live Grokbot corrections: [01 — CoreActorPool sessionId + deliver + commandId exclusivity](issues/01-coreactorpool-sessionid-deliver.md)–[03 — gbot Run Agent: wake + inbox → Focus stream](issues/03-gbot-wake-inbox-focus.md) Status `coded`. Wake hub header later settled on [25 — Grok Bot wake auth Bearer](../llm-connector/issues/25-grokbot-wake-auth-bearer.md). Report [live-grokbot-corrections.md](reports/live-grokbot-corrections.md).
- 2026-09-25 — [05 — Run Agent Actor Grok Bot oneshot](issues/05-run-agent-grokbot-oneshot.md) Status `done`. Alan accepted; squash-landed. Fake Grok stream / Cancel / empty WakeUrl proofs on existing Run Agent Actor.
- 2026-09-25 — Alan lock: remap tickets. [01 — CoreActorPool sessionId + deliver + commandId exclusivity](issues/01-coreactorpool-sessionid-deliver.md)–[03 — gbot Run Agent: wake + inbox → Focus stream](issues/03-gbot-wake-inbox-focus.md) eventual / deferred (do not implement now). [04 — CloudAgents Grok Bot oneshot library](issues/04-cloudagents-grokbot-oneshot.md) = CloudAgents oneshot library (`done`, pointer to [24 — CloudAgents Grok Bot oneshot stream](../llm-connector/issues/24-cloudagents-grokbot-oneshot.md)). [05 — Run Agent Actor Grok Bot oneshot](issues/05-run-agent-grokbot-oneshot.md) implemented on existing RunAgentActor. Then-ticket **06 — Done seam for response concluded** stayed Unsettled under the Grok adapter (superseded the same day; see [06 — Wake response URL](issues/06-wake-response-url.md)). Stage `build`.
- 2026-09-25 — Filed first-slice variant tickets (later remapped). Old [05 — Run Agent Actor Grok Bot oneshot](issues/05-run-agent-grokbot-oneshot.md) Finish-on-response-end story / old TestActor simulation (not current [04 — CloudAgents Grok Bot oneshot library](issues/04-cloudagents-grokbot-oneshot.md)) superseded by the 2026-09-24/25 lock.
- 2026-09-25 — Alan locked an intermediate first slice: gbot wake/webhook is functionally like Cursor Cloud. Destination keep-alive chat wire stays planned.
- 2026-09-24 — Alan locked: streaming Actors including gbot may use mailbox Append when that op exists.
- 2026-09-24 — Alan accepted [arch.md](arch.md). `?test gbot` later / eventual, not current [04 — CloudAgents Grok Bot oneshot library](issues/04-cloudagents-grokbot-oneshot.md).
- 2026-09-24 — Arch published ([arch.md](arch.md), Sequence `module-build`); tickets [01 — CoreActorPool sessionId + deliver + commandId exclusivity](issues/01-coreactorpool-sessionid-deliver.md)–[03 — gbot Run Agent: wake + inbox → Focus stream](issues/03-gbot-wake-inbox-focus.md) filed; Stage was `slice`.
- 2026-09-24 — Spec published ([spec.md](spec.md)); Stage was `spec`. Grill locks in [map.md](map.md).
- 2026-09-24 — Grill closed; locks in [map.md](map.md) Decisions.
- 2026-09-23 — Charted from Nectar + Alan.
