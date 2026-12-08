# Spec Delta

## Purpose

Every piece of aerodynamics the flight model carries is held against published or measured data, or removed (the pilot's close-the-physics scope, Area A): one bench mode, digitised rows that keep their source, a note a module, and for the prop and the motor the claims those rows must bear out (PHB-03, DRN-03, TST-03, TST-06).

## ADDED Requirements

### Requirement: The aero-validation bench
`flightbench --aero-validation <module>` SHALL run a named module's case headless: read only that module's data folder and the drone's spec files, evaluate the sim core's own functions at each row's conditions, and print for every check its source, its locator, the data's value, the model's value, the difference, the tolerance and the margin. It SHALL exit 0 only when every asserted row is inside its tolerance, every known-wrong fails the rows its note names and its data files read; a reported row SHALL never change the exit code.

#### Scenario: A case prints its rows and its margin
- **WHEN** `flightbench --aero-validation prop` runs on a clean checkout
- **THEN** it reads `tools/flightbench/data/aero-validation/prop/` and `assets-src/drone/drone.json` and nothing else, prints a row a check with the datum, the model's value, the difference, the tolerance, the margin and its verdict, and ends with one line counting the asserted, passed, failed, known-wrong and reported rows and naming the worst margin

#### Scenario: The same text twice
- **WHEN** a case runs twice, once in Debug and once in Release
- **THEN** both print the same text

#### Scenario: An unknown module is refused
- **WHEN** the mode is given a module it does not know
- **THEN** it exits 2 and prints the eleven modules

#### Scenario: The list says where each module stands
- **WHEN** `flightbench --aero-validation --list` runs
- **THEN** it prints each of the eleven modules with its note and one state: not researched, researched, passes at a named model, or removed by a named decision

### Requirement: Data rows keep their source
Every digitised row under `tools/flightbench/data/aero-validation/` SHALL carry its source's id and the place in the source it was read from, in a file that states the source, how it was measured, its conditions, its label and how the rows were read. A row SHALL hold the source's own number in the source's own unit, and a value the source does not give SHALL be an empty cell.

#### Scenario: A file without its conditions is refused
- **WHEN** a data file lacks one of the lines `source`, `url`, `what`, `conditions`, `label` or `read`, or a row lacks its locator or has a field too few
- **THEN** the data test fails naming the file, and the bench's reader refuses the file

#### Scenario: A source's rows agree with themselves
- **WHEN** the data test runs on the committed files
- **THEN** each wind-tunnel run's efficiency is its advance ratio times its thrust coefficient over its power coefficient within 0.006, each maker's electrical power is its volts times its amps within the rounding of its printed volts and amps, and each computed thrust is its coefficient at the file's own air density within 0.07 % and 0.004 N

### Requirement: A validation asserts only on rows its model was not built from
A check that compares a table with the rows it was built from SHALL be marked an identity check and SHALL not count as validation. Each module SHALL name a hold-out source, or state that none exists and not call its claim validated. A row whose source does not state a condition its reduction needs SHALL be reported and never asserted on.

#### Scenario: A bench without its air density is reported
- **WHEN** a case prints the rows of a source that states no air temperature, pressure or density
- **THEN** those rows are marked reported, their differences are printed, and the exit code is the same with them and without them

#### Scenario: Every case can fail
- **WHEN** a module's case runs
- **THEN** it also judges the known-wrong its note names, and it exits 0 only if that known-wrong fails

### Requirement: The prop's tables follow measured rows
The thrust and torque tables the rotors fly SHALL be written by a script from measured rows of the named two-blade 10-inch prop, each part labelled measured, derived or assumed with its source, and SHALL be borne out by rows they were not built from.

#### Scenario: Static thrust in the hover's band
- **WHEN** the flown static table is read at each row of the hold-out bench from 8,500 to 9,900 rpm, the bench's thrust reduced with an air density of 1.138 kg/m³
- **THEN** each thrust coefficient is within ±3 % of the bench's

#### Scenario: Torque per thrust
- **WHEN** the flown torque over the flown thrust is read at each row of the hold-out bench from 5,600 to 9,900 rpm
- **THEN** each is within ±3 % of the bench's torque over its thrust

#### Scenario: Thrust in axial flow
- **WHEN** the flown thrust over the static thrust is read along a second wind tunnel's curve of the named prop, for advance ratios to 0.5
- **THEN** each point is within ±0.03 of the curve's, and the advance ratio of zero thrust within ±0.02

#### Scenario: The computed table fails
- **WHEN** the same checks judge model 112's table, the maker's computed file for the 10×4.5MR
- **THEN** it fails the static band at 8,500, 8,800, 9,000 and 9,300 rpm (3.2–4.4 % over) and the torque per thrust at every row (6.5–7.9 % under)

#### Scenario: The tables are rebuilt, never edited
- **WHEN** the build script runs on the committed data
- **THEN** `drone.json`'s `props` tables equal its output, digit for digit

### Requirement: One blade sheet, consistent with the tables
The blade sheet SHALL be one table of chord and section angle by station, read by every model that flies blade elements, built from the named prop's measured geometry and its sections' published data. Its blade-element thrust and torque coefficients SHALL reproduce the flown tables over rotor speed and advance ratio.

#### Scenario: The sheet reproduces the table
- **WHEN** the sheet's thrust and torque coefficients are computed by both blade-element paths that fly (uniform inflow, and annular inflow with tip loss) at 7,000, 9,000, 11,000, 13,000 and 15,000 rpm and the table's own advance ratios to 0.45
- **THEN** each is within ±5 % of the static thrust coefficient and ±10 % of the static torque coefficient of the table's, and the advance ratios of zero thrust agree within ±0.02

#### Scenario: Model 112's sheet fails
- **WHEN** the same test judges model 112's sheet against model 112's table
- **THEN** it fails: 6.0 points of static thrust over at an advance ratio of 0.405, 15.9 points of static torque over there, and zero thrust 0.056 later

#### Scenario: The chord law is written once
- **WHEN** the flapping's and the interference's blade stations are built
- **THEN** their chords and angles are `props.blade`'s, and no second chord law exists in the code

### Requirement: The motor and prop as a system
The motor as flown SHALL be checked against a maker's bench its constants were not derived from, and the bench mode SHALL print the hover's and the punch's numbers at each cargo.

#### Scenario: The motor against an independent bench
- **WHEN** the flown motor is given each row's speed and shaft power of the independent bench from 20 to 80 % throttle, at the row's volts
- **THEN** its supply current is within ±5 % of the row's

#### Scenario: The winding alone fails
- **WHEN** the same check runs with the winding's own 0.046 Ω as the motor's whole resistance
- **THEN** it fails, 13 % under at the 50 % row

#### Scenario: The hover and the punch are printed
- **WHEN** `flightbench --aero-validation motor-prop` runs
- **THEN** for 0.8, 1, 2 and 3 kg of cargo at take-off on a full pack it prints the rotor speed, the duty, the mixer's throttle, the stick, the bus's volts and amps and the power in a static hover, then the full thrust, the thrust-to-weight at each cargo and the punch margin at 3 kg, each within 1 % of the note's table

### Requirement: Every aero module ends resolved
Each of the eleven modules SHALL end with a note in the note's format and a case that passes, or with a decision that removes its model and data; every aero row of the loose-end inventory SHALL end in one of the scope's five resolutions.

#### Scenario: Nothing is left unresearched
- **WHEN** the change is closed and `flightbench --aero-validation --list` runs
- **THEN** no module reads "not researched", and `flightbench --aero-validation all` exits 0
