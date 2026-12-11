# 0001. Record architecture decisions

- **Status:** Accepted
- **Date:** 2026-12-10

## Context

RL Quick Chat is small, but several of its choices aren't obvious from the code:
- how it listens for keys and types into a game
- what it deliberately never does
- how it stores data, and where
- how it's signed and updated

Future readers, contributors among them, need to know *why* as well as *what*.

## Decision

Record significant decisions as short ADRs in `docs/adr/`, numbered sequentially and indexed in `docs/adr/README.md`.

Until the first stable release (the first `v*` tag without a pre-release suffix), ADRs are edited in place while the design settles. Git history and the pull requests keep the trail.

From that release on, an accepted ADR isn't edited. A new ADR replaces it, the old one's status becomes "Superseded by ADR NNNN" with a link to its replacement, and the new one links back.

## Consequences

- The reasoning lives next to the code and is reviewed in the same pull requests.
- An ADR takes a few minutes to write, which is cheaper than rediscovering the reasoning later.
- The first stable release's ADRs describe the app as released, not every turn the design took before it. Those turns are in git history.
