# Spec Delta

## Purpose

Defines the flight log: what one binary log per flight records, so that the flight replays bit for bit and a slow or failed flight can be explained from its log alone (LOG-01, LOG-02).

## ADDED Requirements

### Requirement: The step record is composed from per-subsystem sections
Each block of the step record SHALL be declared in one section beside its subsystem's code: the block's field list, its encoder, its decoder and its size. The log's format SHALL hold only the order of the sections and the record's total size, and SHALL compose the field list, the encoder and the decoder from the sections in that one order. The step record SHALL be written by direct static calls, with no delegate, no interface call and no managed allocation. Composing the record this way SHALL change no byte of it.

#### Scenario: Every record is the same
- **WHEN** `flightbench --golden`, `flightbench --floor` and `worldbench --golden` run, and the newest local flight logs are replayed, after the record is composed from sections
- **THEN** every hash is the same as before, no golden is re-recorded, and every replay exits 0

#### Scenario: The layout is the same
- **WHEN** the header pin test runs
- **THEN** it passes with no re-record: the record's layout in the header has the same names, units, types, offsets and sizes

#### Scenario: The sections add up
- **WHEN** the section-size test runs
- **THEN** the sections' sizes sum to the step record's 3,536 bytes, and each section's field list, encoder and decoder each cover exactly that section's size

#### Scenario: Writing a record costs no more
- **WHEN** `dotnet run -c Release --project tools/flightbench -- --bench` runs before and after, interleaved, and the allocation probe flies 60 s
- **THEN** the step's mean time after is no more than 1.03 times the mean before, and the probe allocates 0 B after the first step

### Requirement: Header entries come from one table with one tag registry
Each header entry SHALL be declared once, beside the spec it describes: its tag, its write, its read and what the header takes when the entry is absent. One registry SHALL list every tag exactly once, in the order the header is written. The header's encode and read SHALL be loops over the registry. A tag SHALL never be reused: a retired entry stays in the registry and is still read. An unknown tag SHALL be reported and skipped, as before. Moving the entries into the table SHALL change no byte of any header.

#### Scenario: The header's bytes do not move
- **WHEN** the header pin test runs after the entries move into the table
- **THEN** it passes with no re-record, for the golden setups and for each map's full pilot setup

#### Scenario: Saved headers read the same
- **WHEN** `tools/replay --summary` reads saved flights, older formats among them, before and after
- **THEN** the two printouts are equal, text for text

#### Scenario: A duplicate tag fails a test
- **WHEN** a second entry is planted with a tag the registry already holds
- **THEN** the registry test fails and names both entries

#### Scenario: A forgotten entry fails a test
- **WHEN** an entry is planted outside the registry, or with no read
- **THEN** the registry test fails and names it

#### Scenario: An unknown tag is still skipped
- **WHEN** a header holds an entry whose tag the registry does not know
- **THEN** the reader reports the entry by its tag and size, skips it, and reads the rest

### Requirement: A field is logged unless it is named as not logged
One check SHALL prove by reflection that every field of the flight's state, the stick sample, the step's trace and each logged spec is carried by the log: it sets each field, writes it, reads it back and compares. A field that is not logged SHALL be named in one short list with its reason. No hand-kept list of logged field names SHALL remain.

#### Scenario: Today's types pass
- **WHEN** the check runs on the types as they are
- **THEN** it passes, and every field it skips is in the "not logged, because" list with a reason

#### Scenario: A new unlogged field is caught
- **WHEN** a field is added to a logged type and is not written to the log
- **THEN** the check fails and names the type and the field

#### Scenario: The lists are gone
- **WHEN** the runtime is searched for the hand-kept name lists
- **THEN** none of the 43 remains

### Requirement: The model's and the format's numbers live in one small file
The physics model's number and the log format's number SHALL be declared in one small file that holds nothing else, under the names every caller already uses. The history of the models SHALL be kept as a document, not as comments in the format's source.

#### Scenario: A bump is one line
- **WHEN** the model's number is raised
- **THEN** the diff of the runtime's version file is one changed line

#### Scenario: Nothing else moved
- **WHEN** the tools and the Unity project are built and `flightbench --golden` runs after the move
- **THEN** both build, and every hash is the same
