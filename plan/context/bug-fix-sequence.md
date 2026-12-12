# Bug-fix sequence

The sequence for a ticket folder whose ticket has Type `bug-fixing`.

1. Investigate finds the cause before any fix. It reproduces the bug, or names the evidence that shows it, and traces it to the code that is wrong. It writes `<nn>-investigate.md` with the cause, the files and functions involved, and the smallest fix it suggests. If the cause differs from what the ticket says, it corrects the ticket's Process and Inputs. It changes no source code.
2. Build follows [[plan/context/build-work2.md]] and writes `<nn>-build.md`.
3. Review follows [[plan/context/review-work2.md]] and writes `<nn>-review.md`.
4. Refactor follows [[plan/context/refactor-work2.md]] and writes `<nn>-refactor.md`.
5. Doc follows [[plan/context/doc-work2.md]] and writes `<nn>-doc.md`.

Follow the shared rules in [[plan/context/ticket-rules.md]].
