# CONTEXT

Projects live in `plan/<slug>/`.

## Folder map

- `plan/<slug>/` — one Project
- [[roadmap/]] — the Roadmap

## New Project

When you create a new Project, write its map first: `plan/<slug>/map.md`, as the map element of [[context/project-work.md]] defines it.

No Project folder counts as started without its map.

## Step files

In the Project sequence, follow these step files:

- spec: [[context/spec-work.md]]
- arch: [[context/arch-work.md]]
- build: [[context/build-work2.md]]
- refactor: [[context/refactor-work2.md]]
- review: [[context/review-work2.md]]
- document: [[context/doc-work2.md]]

Spec and arch have no version-two files. Follow the original `spec-work.md` and `arch-work.md`.

## Routing

- You want the step elements: [[context/project-work.md]]
- You want the stage of a Project: `plan/<slug>/project.md`
- You want the Roadmap: [[roadmap/]]

## Project CONTEXT.md

A Project folder's CONTEXT.md names the elements of [[context/project-work.md]] that apply, in that Project's sequence.

Write that file when that Project is about to be worked.

It is not backfilled onto Projects that already exist.

## Handoff

Once you are inside a Project folder that has CONTEXT.md, that file takes over.
