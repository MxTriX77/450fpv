# Aero-validation data

The published and measured data that `flightbench --aero-validation <module>` holds the flight model against (`openspec/changes/w26-aero-validation`). One folder a module, named as the module. A case reads only its own folder and `assets-src/drone/drone.json`.

Each module's note, `docs/reviews/aero-validation/<module>.md`, says what each file is for, the tolerance and the result.

## The file format

- CSV, UTF-8, LF line ends, a point for the decimal mark, no quotes, no thousands separators. A field holds no comma.
- **Comment lines first**, each `# key: text`:
  - `source`: the short id the rows carry, then the full citation.
  - `url`: where it was read.
  - `what`: what the rows are.
  - `conditions`: how it was measured or computed, in the source's own terms; what the source does not state is named.
  - `label`: measured, published or derived.
  - `read`: how the rows got here (a served text file, a table in a page, a figure read by eye) and the day.
  - Others as needed: `prop`, `motor`, `coefficients`, `resolution`, `density`, `use`, `note`.
- **Then one header row** of column names in snake case, each with its unit as a suffix (`_g`, `_nm`, `_pct`, `_v`, `_a`, `_w`, `_c`, `_deg`); a coefficient or a ratio has none.
- **Then the rows.** Every row ends with `source` (the id) and `locator` (the file, table or figure in the source the row was read from), so a row keeps its origin when rows are merged.
- An empty cell means the source does not give the value, or it could not be read. A value is never filled in from a neighbour.
- A row is the source's own number in the source's own unit. Nothing here is converted, smoothed or reduced: a case does that, in code, where it can be read.

## Adding data

- Read a row from the source itself, never from memory or from a summary of it.
- A figure read by eye says so in `read`, with the reading's uncertainty in `resolution`.
- A source that does not state its air density, its dwell or what its throttle is a share of says so in `conditions`. Its rows may still show a trend; they are reported, not asserted on, until the missing condition is known.
- A file whose licence forbids copying is not added (D-089): cite it in the note and keep the rows out.
