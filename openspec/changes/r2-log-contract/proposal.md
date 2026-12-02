# Proposal: r2-log-contract

**Owner:** physics-engineer. **Reviewers:** qa-engineer, and a fresh code review and plan-conformance review for each Complex unit (D-034). **Tier:** Complex (D-033): the log is the contract every physics change passes through. The design is written here by the orchestrator on Fable; Opus applies it (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 2: later changes to the physics must be easier); VISION.md §4 (the log must say what happened in the physics). **Requirements:** LOG-01, LOG-02.

## Why

The flight log's format is kept by hand, and every physics change passes through it. A logged value is written in up to five hand-kept places in one 2,067-line file: the field list, the encoder, the decoder, the size constants and a name list. A setup value adds a header tag, a write entry inside a 769-line method, a read case and an "absent" default inside a 629-line method, and a line in another name list. In one month 37 % of the commits to the rest of the sim core also touched the log's folder, and two branches once took the same header tag. With four agents working in parallel, these two files are where their branches meet.

## What Changes

- **Step-record sections** (unit 2.20): each block of the step record gets its field list, its encoder and its decoder in one static class beside its subsystem. The format's file composes them in the fixed order.
- **Header entries as a table with one tag registry** (2.21): one entry per tag holds its write, its read and its default when absent, beside the spec it describes. The header's encode and read become loops over the registry, and a duplicate tag fails a test instead of a merge.
- **Logged by default** (2.22): one reflective check replaces the 43 hand-kept name lists, with a short "not logged, because" list.
- **The model history out of the code** (2.23, Quick, beside this change): the history's comment lines move to a document, and the model's and the format's numbers to a small file of their own, so a bump is a one-line conflict.

## Non-goals

- No byte of any log changes: no step record, no event, no header. No golden is re-recorded and the header's pin does not move.
- No log format step and no new field. The format stays 73, as `r1-measurements` 1.07 leaves it.
- No table-driven encoder on the flight thread: the step record is still written by direct static calls, with no delegate and no interface.
- No change to what the summary reader or the dump prints.
- The compact log for small storage is phase 3.
- The old-law switches are not grouped or retired here: that is `r2-law-switches`.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `physics-log`: adds how the log's format is declared: the step record composed from per-subsystem sections, the header's entries in one table with one tag registry, the logged-by-default check, and where the model's and the format's numbers live. It is still a delta of the open change `p6-flight-core`. The delta only adds requirements.

## Impact

- **New:** one section file per block's subsystem (in the contact, tether, wind and flight folders), the header's entry files beside their specs, the tag registry, the reflective coverage test, a small file for the two version numbers, `docs/physics/model-history.md`.
- **Changed:** `LogFormat.cs` (it keeps the order and the sizes), `LogHeader.cs` (its encode and read become loops), the suite's log-coverage tests, `StaticInitTests.cs` (the registry is one load-time field).
- **Moved:** the log's writer, reader and layout builder, and `NamedValue`, to the low folder that `r2-step-phases` 2.28 makes; their namespaces stay.
- **Decisions:** the log contract's shape is recorded with 2.20 (planned as D-133).
- **Branches:** the units branch from the build branch and open their PRs into it, and this change lives there too (D-131).
