# Spec Delta

## Purpose

The app's extension points, so that a new drawn part, a new option, a new control or a scripted check plugs into one place and a phone can later replace the desktop's sources: the smoke test as its own assembly, the flight view interface, launch options, app commands, the read-only flight readout and one tolerant store for the profile's files (TST-01, INP-04).

## ADDED Requirements

### Requirement: Scripted runs do not depend on window focus
A scripted run of the player (the smoke test and the benches) SHALL give the same result whether or not its window has the focus. The scripted walk SHALL drive the app through app commands, not through a simulated keyboard device.

#### Scenario: The smoke test passes behind another window
- **WHEN** `450fpv.exe -smoketest -windowed` runs with another window in front of it for the whole run
- **THEN** it prints the same `[Smoke] ok` lines as a focused run and exits 0, with zero error lines in its log

### Requirement: The smoke test lives outside the app's flow
The smoke test SHALL live in an assembly of its own and SHALL drive the app through a small driver the flow exposes: play, choose, fly, back to the menu, and the state. Its walk SHALL be cut into named steps. Moving it SHALL change no check.

#### Scenario: The same checks before and after
- **WHEN** the smoke test runs on the build before the move and on the build after
- **THEN** the two runs' `[Smoke] ok` lines are the same as text, with the figures that vary from run to run masked, and both logs hold zero error lines

#### Scenario: The flow holds no smoke code
- **WHEN** the flow's source is searched after the move
- **THEN** it holds the driver and no step of the walk

### Requirement: A drawn part of the flight is one view
Each drawn part of the flight (the line, the legs, the props, the lens's water, the plants, the wet look, the map marker) SHALL implement one view interface with three calls: begin a flight, draw an instant, end. The flight scene SHALL keep the views in one list and call them in the list's order, which SHALL be the call order of the build before. A view SHALL take the flight only through the context it is given. The camera's field latch and the HUD SHALL be classes of their own. Introducing the interface and the split SHALL change no drawn frame and no log.

#### Scenario: The frames are the same
- **WHEN** the smoke run's shots at a fixed seed with the feed's noise off are captured before and after
- **THEN** every shot that was byte-stable across two captures at the base is byte for byte the same, and every other shot's luma and fine-structure measures stay within its own base-to-base noise

#### Scenario: The log is the same with every part drawn
- **WHEN** the tests that fly a flight with the plants, the pieces and the lens drawn and compare its log with the same flight undrawn run
- **THEN** each passes: the logs are bit for bit the same

#### Scenario: The app's tests hold
- **WHEN** the app's EditMode tests run in batch mode after each unit
- **THEN** the failing tests are the frozen baseline's, by name, and no more

### Requirement: Launch options are parsed once
The player's launch options SHALL be parsed in one place into one typed value that every feature reads. A file in the profile folder SHALL be a second source, overridden by the command line. No other code SHALL read the process's command line.

#### Scenario: One reader
- **WHEN** the app's and the editor's sources are searched for reads of the process's command line
- **THEN** the parser is the only one

#### Scenario: The file tells a build what to do
- **WHEN** the smoke test's flags are given only in the options file and the player is started with no arguments
- **THEN** the smoke test runs and prints the same `[Smoke] ok` lines as with the flags on the command line

#### Scenario: The command line wins
- **WHEN** an option is set one way in the file and another way on the command line
- **THEN** the player uses the command line's value

### Requirement: One place turns input into app commands
The app's own controls (view, restart, map, noise, the sticks' overlay, pause, back, the menus' moves and confirm, the review scenes' keys) SHALL be named commands. Input sources SHALL fill the frame's set of commands, the keyboard being the first source, and features SHALL ask the set, never a device. The keyboard SHALL be read only in the keyboard command source, in the keyboard's stick device and in the noclip camera's movement. A command SHALL never carry a stick: stick reading stays independent of the frame (INP-04).

#### Scenario: The keys still work
- **WHEN** the app's command tests press the view key and the map key through the keyboard source
- **THEN** the view changes and the map opens, as before

#### Scenario: The keyboard is read in three places
- **WHEN** a test scans the app's sources for reads of the keyboard
- **THEN** it finds them only in the three listed files, and a read planted anywhere else fails it

#### Scenario: The stick's timing is untouched
- **WHEN** `radioprobe --latency --from <recording>` runs before and after
- **THEN** the arrival-to-first-step p50 and the arrival-to-motor-command p50 are each within 0.1 ms of before

### Requirement: The drawn side reads the flight through a read-only readout
The drawn side (the plants, their pieces, the lens's water, the line's view, the flight scene) SHALL read the flight only through one read-only interface that exposes exactly what it reads, each member stating that it is safe to call from the render thread while the flight steps. The session's flight core SHALL NOT be reachable from the app's assembly. Introducing the readout SHALL change no step code and no result.

#### Scenario: The core is out of reach
- **WHEN** a view in the app's assembly is made to read the session's flight core
- **THEN** the project does not compile

#### Scenario: The log is the same with every part drawn
- **WHEN** the three tests that compare a drawn flight's log with the undrawn one run after the readout is in
- **THEN** each passes, bit for bit

#### Scenario: No result moves
- **WHEN** `flightbench --golden`, `flightbench --floor` and the sim suite run after the readout is in
- **THEN** every hash is the same, and the suite fails only the frozen baseline's tests by name

### Requirement: The profile's files load through one tolerant store
The profile's files (the last setup, the quality preset, the calibration, the controller's settings) SHALL be saved and loaded through one store. A load SHALL tolerate a missing key by taking its default, and a file that cannot be read by giving the defaults and the reason. No caller SHALL use a load that throws. The pilot's rain choice SHALL be mapped to its saved name, its shown name and the sim's level in one place.

#### Scenario: Old files still load
- **WHEN** profile files saved by the build before are loaded
- **THEN** each loads to the same values as before

#### Scenario: A broken calibration file does not stop a screen
- **WHEN** the calibration file cannot be read and the menu, the Play screen, the Calibrate screen and a flight's start each load it
- **THEN** each gets the defaults and the reason, and none throws

#### Scenario: One rain mapping
- **WHEN** the app's sources are searched for a mapping of the rain choice
- **THEN** the one mapping is the only place that names the three levels
