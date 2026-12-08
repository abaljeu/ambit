# Cursor scope

## 1. Work

Grok sends Cursor one instruction. Cursor writes its findings into the ticket file. There is no separate scope report. Grok then finishes the ticket or implements it.

## 2. Send

Grok calls Task with

- `subagent_type`: `explore`
- `model`: `composer-2.5-fast`
- `description`: Scope `<ticket name>`

The prompt names

- `.agents/subagents.md`
- `plan/context/cursor-scope.md`
- the mode: `write-ticket` or `implement`
- the slice sentence, or the ticket path
- the ticket file path `plan/<slug>/issues/<nn>-<name>/<nn>-<name>-ticket.md`

## 3. Findings

Cursor writes only the ticket file. Each finding is one checkbox line in the section named below. The lines use the Technical writing form in [Writing markdown](.agents/rules/writing-markdown.md).

The findings obey numbers get names in [Refer by name](.agents/rules/refer-by-name.md) before they are done.

### write-ticket

Cursor creates the ticket from the template in [ticket-work.md](ticket-work.md) and fills these lines.

- Inputs: current type and function signatures this change uses
- Inputs: each constructor, match, and caller, with file and function
- Inputs: each named test that already exists, its file, and what it checks
- Inputs: the helper that already does the same job, with file and function
- Outputs: source files this slice would change
- Outputs: tests this slice would add or change

### implement

Cursor rechecks the ticket's Inputs against the code.

- A checked Inputs line that differs from the code becomes unchecked, with the code's present fact after it.
- Each named new test in Outputs gets one line on how it observes the change at a public seam.

## 4. Then

`write-ticket`: Grok finishes [ticket-work.md](ticket-work.md) from the ticket file.

`implement`: Grok fills [build-work.md](build-work.md) from the ticket file.

### Checked Inputs

The build trusts the ticket's checked Inputs lines. The build reads the code again only for these lines:

- an unchecked Inputs line
- a line where the code has visibly changed since the ticket was written

The ticket's first Process step applies only to those lines. That step stops when an input is missing or does not match the code.

Grok's Fill context is the ticket and the slice. For write-ticket, that context also includes the files the ticket names for the edit.

## 5. Done

- the findings are in the ticket file
- each item is one fact
- Grok wrote the ticket or the source from that ticket
- a bare ticket id fails the ticket: `ticket 102` fails, and `102 — Place Parse changes as Order.Change` is the named form
