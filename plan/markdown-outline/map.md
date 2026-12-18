# Markdown outline

## 1. Problem

A person Parses a markdown File. Today a top-level `#` heading owns the Nodes that follow it, until the next `#` heading. Alan asked on 2026-12-18 that a top-level `#` heading take no children.

## 2. Solution

Parse places a top-level `#` heading, and the lines that today sit under it, as siblings at the top level of the File. Headings at level 2 and deeper keep today's nesting. Write-back of a re-saved File keeps the same text and the same `#` count.

## 3. Scope

This Project starts with one ticket, [01 — A top-level heading takes no children](issues/01-top-level-heading-takes-no-children/01-top-level-heading-takes-no-children-ticket.md).

Markdown list, sentence, and table rules stay with [Document formats](../document-formats/project.md). This Project changes heading parentage for a top-level `#` heading.
