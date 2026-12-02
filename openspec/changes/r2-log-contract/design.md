# Design: r2-log-contract

## Context

See proposal.md for why. The evidence, by audit and section name (the audits and the plan of works are the orchestrator's local planning files in `.claude/refactor/`, not in the repository, so they are cited and not copied):

- **Architecture audit:** §1.2 "Coupling hot spots" (the log contract as the sim's hub; what changes together), §1.3 "Extension points today" (a new physics effect, steps 6 to 8), problem P1 "The log contract is hand-kept and every physics change passes through it", proposals S1a to S1d and part of S6, and its hazards for whoever implements.
- **Physics audit:** §1.7 "How a new effect plugs in today", proposal P12a (a table-driven step record).

| Fact | Value | Label |
|---|---|---|
| `LogFormat.cs` | 2,067 lines, 54 % of them comments: the model history | measured |
| Its longest methods | the field list 183 lines, the decoder 166, the encoder 164 | measured |
| `LogHeader.cs` | 2,655 lines; its encode is 769 lines and its read 629, one method each | measured |
| The step record | 3,536 bytes, in about 20 blocks, each marked by a comment in the field list | measured (the code) |
| Places a logged value is written by hand | up to 5: the field list, the encoder, the decoder, the size constants, a name list | measured |
| Hand-kept name lists | 43: 38 in the header's file, 5 in the format's | measured |
| Header tags | 36, numbered by hand in one list | measured |
| How the header is laid out | a run of entries, each a tag, a size and a body; an unknown tag is reported and skipped | measured (the code) |
| Commits to the rest of the sim core that also touched the log's folder | 37 % of 231 in one month | measured |
| Bumps in that month | the model number 56 times, the format number 33 | measured |
| What a one-flag law cost in the header | 23 new lines and a test-list edit | measured (model 109) |
| Encoding a step record | about 4 µs, under 1 % of the step | measured (physics audit §1.2) |
| Log format | 73 after `r1-measurements` 1.07, unchanged here | measured |
| Physics model | 109, unchanged | measured |

## Goals / Non-Goals

**Goals:** a new logged value is declared once, beside its subsystem; a new header entry is one entry and one registry line; two branches cannot take the same tag without a failing test; a version bump is a one-line conflict.

**Non-Goals:** see the proposal. In addition, this change adds no physics and logs nothing new. The model and its equations, the 1 kHz step and the randomness are as they are, and every logged byte stays where it is.

## Decisions

**1. Sections for the step record, a table for the header.** Two proposals met: one table that drives encode and decode for both (physics audit P12a), and static section code per subsystem (architecture audit S1a). The step record is written on the flight thread every step, so it takes the static shape: direct calls, no delegate, no interface, nothing allocated. "Declared once" is then met by the reflective check of decision 6. The header is written once per flight, off the flight thread, so it becomes a table.

**2. A step-record section** (2.20) is one static class beside its subsystem's code, for one block of the record. It holds three static methods and one constant:
- `Fields`: adds the block's fields (name, unit, type) to the layout builder, in the block's order;
- `Encode`: writes the block from the state, the stick or the trace through the writer, passed by reference;
- `Decode`: reads it back through the reader;
- `Size`: the block's bytes.

`LogFormat` keeps what is shared: the order of the sections, the record's total size and the block kinds. Its field list, its encoder and its decoder become the same sequence of section calls, one line a section, in today's order. The blocks are the ones the field list's comments already mark (the state and the stick, the controller, the air, the contacts, the wind at the hubs, the rain, the rotors' blocks, the airframe's modes, the line, the strikes, the legs, the bells, the shafts, the heat, the arms).

**3. What holds the bytes still.** A section's `Fields`, `Encode` and `Decode` are today's lines, moved. Three checks, each of which exists or is one test:
- the goldens hash every step record, and the newest local logs replay;
- the header's pin (`r1-measurements` 1.02) holds the record's layout, field by field with names, units and offsets, because the header carries it;
- a new test: the sections' sizes sum to the record's size, and each section's `Fields`, `Encode` and `Decode` cover exactly its `Size`.

**4. The codec's own types move down.** The layout builder, the writer and the reader are private to `LogFormat` today. The sections need them, and the sections live in the areas' folders, so the three become internal types in a file of their own, in the low folder that `r2-step-phases` 2.28 makes for the JSON reader. Their namespace stays, so no caller's `using` changes and the static-state test's type names stay. `NamedValue` moves the same way in 2.21, which removes the wind folder's only reason to reach into the log's. The layering test of 2.28 then allows the areas to use the codec, and the log's composition to use the areas.

**5. A header entry** (2.21) is one record: its tag, its name, whether it is written for this flight, its write, its read, and what the header takes when the entry is absent. An entry's code is today's lines from the encode's block and the read's case, moved into a static class beside the spec it describes. The header's own fields stay where they are: this unit moves code, not data.
- **One registry** lists every entry once, in the order the encode writes them today. That order is the header's byte order, so the registry's order is fixed by the pin.
- **Encode** walks the registry and writes each entry that is present. **Read** looks each tag up in the registry; an unknown tag is reported and skipped, as today. After the loop, each absent entry's default runs, in today's order, since some defaults read what another entry set.
- **A tag is never reused.** A retired entry stays in the registry as read-only.
- **A test** fails on a duplicate tag, on a tag missing from the registry, and on an entry with no read.
- **Entries name static methods, never lambdas.** A lambda with no capture makes the compiler cache a delegate in a field named by an ordinal, which is what the static-state test had to chase before `r1-measurements` 1.07 removed the last one. The registry itself is one load-time field, listed once in that test.

**6. Logged by default** (2.22). The 43 name lists each say by hand "these fields of this type are logged", and a test compares the list with the type. One reflective check replaces them: it sets every field of the state, the stick, the trace and each logged spec to a value of its own, writes them through the encoder or the header, reads them back, and fails for any field that did not come back, unless a short "not logged, because" list names it with its reason. Adding a field to a logged type without logging it then fails, with no list to edit. The lists go, and the static-state test loses their rows.

**7. The model history out of the code** (2.23, Quick). The history's comment lines go to `docs/physics/model-history.md`. The model's number and the format's number go to a small partial file of the same class, so their names stay and a bump touches one line of one small file. It also deletes the past layouts' size constants if nothing reads them once `r2-law-switches` 2.04 has removed the audits that did; a search decides.

**8. The order on the shared files.** `LogFormat.cs`: `r1-measurements` 1.07, then 2.20, 2.23, 2.22. `LogHeader.cs`: 1.07, then `r2-law-switches` 2.04, 2.05 and 2.06, then 2.21 and 2.22, then `r2-law-switches` 2.26 ◇. 2.20 and 2.04 share a group but no file. `StaticInitTests.cs`: 1.07, then 2.21, then 2.22.

## Risks / Trade-offs

- [A moved line changes a byte] → Every record is hashed by the goldens; the header's pin holds the layout and the header's bytes; saved flights replay.
- [The section calls cost time on the flight thread] → Encoding is under 1 % of the step. `flightbench --bench` must not be worse (a new mean of no more than 1.03 times the old, interleaved), and the allocation probe must read 0 B.
- [The registry's order drifts from the encode's] → The pin fails on the first byte out of place.
- [An absent entry's default runs in a different order] → The round-trip tests, and the headers of saved older-format flights read to the same values as before, compared field by field.
- [Feature work adds a field or a tag while a unit is open] → The units rebase; a new tag lands as a registry line, and the duplicate-tag test catches a clash.
- [The reflective check passes a field that is logged wrongly] → It checks presence, not meaning; the goldens and the replay still check values.
- [A moved type breaks Unity's references or a name list] → Files move with their `.meta`; namespaces stay; the static-state test's names are checked in each unit.

## Open Questions

- Whether a section holds one block or all of a subsystem's blocks is 2.20's to settle per area; the record's order is fixed either way. It does not change the tasks.
