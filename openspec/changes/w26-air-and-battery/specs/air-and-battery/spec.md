# Spec Delta

## Purpose

The pilot's close-the-physics scope, B2, B3 and B5 (`D-175`, `D-176`, `D-TBD-c` and `D-TBD-d`): the flight's air and its reach, the pack as an equivalent circuit with a temperature, and the verdict on rain on the props. Numbers marked "by hand" are the design's hand arithmetic; each test asserts the literal its hand-calculation script prints (TST-06).

## ADDED Requirements

### Requirement: The air is the flight's
A flight SHALL take its air temperature, field elevation and relative humidity from its setup and record them in its log's header. Its density SHALL follow the ideal-gas law with humidity and its viscosity Sutherland's law, each as a ratio to the standard atmosphere's sea-level air (15 °C, 101 325 Pa, dry).

#### Scenario: The seasons' and the heights' density
- **WHEN** the air's state is made for Frost (−15 °C, humidity 0.8), Cold (0 °C, 0.8) and Hot (30 °C, 0.5) at sea level, and for 15 °C dry air at 1000 m and at 1500 m
- **THEN** the density ratio is 1.1156, 1.0530, 0.9430, 0.8870 and 0.8345, each within 0.0005, and the viscosity ratio is 0.9170, 0.9590 and 1.0399 for the three temperatures, each within 0.0005

#### Scenario: The header carries the air
- **WHEN** a flight with an air is logged and its log is replayed without Unity
- **THEN** the header's dump prints the temperature, the elevation, the humidity, the pressure and the density, and the replay matches every state bit for bit

#### Scenario: Rain needs liquid water
- **WHEN** a setup asks for rain in an air below 0 °C
- **THEN** the flight is refused at setup with a message that says so

### Requirement: The reference air flies model 112's bits
A flight whose air is the reference (15 °C, 0 m, dry), and a flight whose setup has no air, SHALL step exactly as model 112 does: every ratio the air makes SHALL be exactly 1 there and every difference exactly 0.

#### Scenario: Exact ones
- **WHEN** the air's state is made at the reference
- **THEN** the density, viscosity, kinematic-viscosity and fall-speed ratios have the bits of 1.0, and the temperature's difference from the reference has the bits of 0.0

#### Scenario: No golden moves
- **WHEN** the goldens are flown with no air, and the powered golden is flown again with the reference air
- **THEN** every golden pin matches, the two powered flights' states are equal bit for bit over 5 s, and a golden's header keeps its bytes

### Requirement: The air reaches every force it makes
The density ratio SHALL scale the rotors' thrust and torque with the published table's coefficients held, the H-force, every induced velocity (the vortex ring's, the ground and ceiling effect's, the own wake's, the interference's and the flapping's), the body's, the coil's and a loose piece's drag, the line's drag and the wash at it, and the drops' fall speed. The motors SHALL convect in the air's viscosity and conductivity, and SHALL start at its temperature with their copper's resistance and their magnets' flux at that temperature.

#### Scenario: The hover follows the density
- **WHEN** the exact drone hovers in still air with 1 kg and with 3 kg of cargo in Frost, Cold and Hot at sea level and in 15 °C air at 1000 m and 1500 m
- **THEN** its mean rotor speed is 0.948, 0.975, 1.029, 1.061 and 1.093 times the reference hover's, each within 0.3 % (the density ratio's inverse root, with the table's own trend), and its motor current is within 1 % of the reference hover's

#### Scenario: The hover command moves by the computed amount
- **WHEN** the same hovers are flown on a full pack
- **THEN** the mixer throttle differs from the reference hover's by the hand calculation's points within 0.3 point (by hand on model 112's pack: −2.3, −1.1, +1.3, +2.7 and +4.1 points with 1 kg, and −2.8, −1.4, +1.6, +3.3 and +5.1 with 3 kg)

#### Scenario: Full command gains less than the density
- **WHEN** the rotors run at full command on a stiff supply in Frost and in 15 °C air at 1500 m
- **THEN** the thrust is the root of the motor's law that the hand calculation prints, within 0.5 %, and its change is smaller than the density's (by hand on model 112's pack: +5.1 % for +11.6 % of density, and −8.4 % for −16.6 %)

#### Scenario: The unscaled tables fail
- **WHEN** the known-wrong is flown, the air's density in the induced velocities and the drag but not in the rotors' tables
- **THEN** its hover's rotor speed does not move and the scenario "The hover follows the density" fails

#### Scenario: The ring forms at the thin air's rate
- **WHEN** the same held descent enters the vortex ring in the reference air and in 15 °C air at 1500 m
- **THEN** the entry event's induced velocity at 1500 m is 1.095 times the reference's, within 1 %

#### Scenario: A cold motor is a cold motor
- **WHEN** a flight starts in Frost
- **THEN** at step 0 each motor's winding is 5.4 mΩ under its reference value within 0.1 mΩ and its torque constant is 3.6 % over its reference value within 0.1 %, and in the reference air both differences are exactly 0

### Requirement: The setup shows the air
The setup SHALL offer the air as four seasons (Frost −15 °C, Cold 0 °C, Mild 15 °C, Hot 30 °C; Mild by default) and the field's elevation from 0 to 2000 m in 100 m steps (0 by default), and, with Frost or Cold only, whether the packs were kept warm (the default) or cold-soaked. It SHALL offer no rain with Frost, and SHALL remember the three choices with the rest of the setup.

#### Scenario: The default setup is the reference flight
- **WHEN** the setup is left at Mild and 0 m
- **THEN** the session's flight steps bit for bit as the same session's flight built with no air

#### Scenario: The row says how the air differs
- **WHEN** Frost is chosen at 0 m, and Mild at 1500 m
- **THEN** the small line under the Air row reads "Air 12 % denser than at 15 °C, sea level" and "Air 17 % thinner than at 15 °C, sea level", and with Mild at 0 m there is no such line

#### Scenario: Frost has no rain
- **WHEN** Frost is chosen while Rain is selected
- **THEN** the rain becomes Sunny, the Rain row offers Sunny only, and the screen says "No rain in frost"

#### Scenario: An old saved setup loads
- **WHEN** a `setup.json` without the air's keys is loaded
- **THEN** it loads as Mild, 0 m and kept-warm packs, with no error

### Requirement: The pack is an equivalent circuit from published data
Each cell SHALL be an open-circuit voltage, a series resistance and two resistor–capacitor pairs on its state of charge and its temperature, built from the Molicel P50B's data sheet and published same-class pulse data, and SHALL reproduce the published data it was not built from within the stated tolerances.

#### Scenario: The rows the cell is built from
- **WHEN** a cell at 23 °C and half charge takes a current step, and a full cell is discharged at 5 A from −40 °C in still air
- **THEN** the first one's resistance at 10 s is 12.8 mΩ within 10 % and at the first sub-step is between 6.5 mΩ and 8.2 mΩ, and the second one's lowest voltage in the first 100 mAh is within 0.25 V of 2.63 V

#### Scenario: The sheet's rate chart, held out
- **WHEN** the cell is discharged from full at 23 °C in still air at 0.5C, 1C, 10 A, 20 A and 30 A
- **THEN** its voltage at 1000 mAh is 3.92, 3.88, 3.81, 3.70 and 3.60 V, each within 0.04 V, and up to 20 A its capacity and its energy to the cut-off are within 3 % of the sheet's

#### Scenario: The sheet's hot end, held out
- **WHEN** the cell is discharged at 50 A and at 60 A from 23 °C in still air
- **THEN** it reaches 80 °C having delivered 2544 mAh and 2144 mAh, each within 20 %

#### Scenario: The cold curve recovers, held out
- **WHEN** the cell is discharged at 5 A from −40 °C in still air
- **THEN** after its first dip it is between 3.3 V and 3.7 V at 613 mAh (the sheet: 3.49 V), and it delivers 4171 mAh to the cut-off within 6 %

#### Scenario: A cold pulse, held out
- **WHEN** the same 10 s pulse is taken at −5 °C and at 25 °C
- **THEN** the resistance at −5 °C is 1.98 times that at 25 °C, within 15 %

#### Scenario: Energy is conserved
- **WHEN** any current history is run through a cell
- **THEN** the chemical energy drawn equals the terminal energy plus the resistors' heat plus the pairs' stored energy, within 1e-9 of it

### Requirement: A punch-out sags with a lag and recovers
The bus voltage SHALL fall at once by the series resistance and further over seconds as the pairs charge, and SHALL recover over seconds after the load falls.

#### Scenario: The lag and the recovery
- **WHEN** the exact drone with 3 kg hovers 60 s on a full pack at 15 °C, takes full command for 3 s and returns to the hover
- **THEN** the bus is at least 0.3 V lower 3 s into the punch than 0.2 s into it (0.6 V by hand), at least 0.3 V under the hover's own level 0.5 s after the punch (0.6 V by hand), and within 0.1 V of that level 30 s after

#### Scenario: A pure resistor fails it
- **WHEN** the known-wrong pack flies the same punch, one resistor of the pack's own 10 s resistance and no pairs
- **THEN** its bus is level through the punch and at its hover level at once, and the scenario "The lag and the recovery" fails

### Requirement: The pack has a temperature
Each pack SHALL carry its cells' temperature as a state, heated by the circuit's losses and the entropic heat, cooled by the air at the drone's airspeed and in the rotors' wash, and starting at the air's temperature or at the setup's kept-warm temperature. The circuit's resistances SHALL follow it.

#### Scenario: A cold pack sags hard and warms in flight
- **WHEN** the exact drone with 3 kg lifts off in Frost on cold-soaked packs and hovers 5 minutes
- **THEN** its hover mixer throttle at liftoff is at least 3 points over the same flight's on kept-warm packs (4.7 by hand), the packs warm by at least 15 K in the 5 minutes (25 K by hand), and the throttle comes back by at least 2 points (3 by hand)

#### Scenario: An isothermal pack fails it
- **WHEN** the known-wrong pack flies the same flight with an infinite heat capacity
- **THEN** its throttle does not come back and the scenario "A cold pack sags hard and warms in flight" fails

#### Scenario: The climb-out at 3 kg is printed
- **WHEN** the battery bench flies a full punch with 3 kg on a full pack in Mild, Frost kept warm, Frost cold-soaked, Hot, and Hot at 1500 m
- **THEN** it prints each one's bus voltage and thrust-to-weight at 0.2 s and at 3 s, and every thrust-to-weight is above 1.2 (the least by hand: 1.58, cold-soaked at 3 s; 1.4 at the end of the cold resistance's band)

#### Scenario: Cold against warm is printed
- **WHEN** the battery bench flies a hover to the 3.0 V warning and on to the cut-off with 1 kg and with 3 kg in Mild, Frost kept warm and Frost cold-soaked
- **THEN** it prints each flight's time to each, its liftoff throttle, its lowest bus voltage, and the packs' temperature at 0, 2, 5 and 10 minutes and at the end, with the pure-resistor pack's row beside each

### Requirement: The controller and the OSD see the pack
The flight controller's sag compensation and the OSD's voltage SHALL read the bus voltage the circuit makes, with its lag.

#### Scenario: Sag compensation follows the lagged sag
- **WHEN** the punch is flown with `vbat_sag_compensation` 100
- **THEN** the sag filter's voltage is within 0.1 V of the bus 1 s into the punch and keeps following it down, and the share taken off the motors' top is Betaflight's law of that voltage

#### Scenario: The OSD's voltage
- **WHEN** the punch is flown
- **THEN** the published pack voltage is each field's mean bus voltage within 0.05 V, and the low-voltage flag is set in every field whose mean is under 3.0 V a cell

### Requirement: Rain on the props is written off by numbers
The rotors SHALL take nothing from the rain while its computed effects stay under their thresholds (1 % of the hover's current or 1 point of its command at the level's mean rate for a mean effect, 10 % of an already-flown source in its band for a fluctuation), and a test SHALL hold those inequalities from the blade's table and the rain's levels.

#### Scenario: The drops' torque is under one per cent at each level's mean rate
- **WHEN** the drops' momentum torque on a rotor is computed for the 1 kg hover at the levels' mean rates, 6.25 and 30 mm/h, with the inner half's deposit streamed to the tip
- **THEN** it is under 1 % of the rotor's torque at each (by hand 0.12–0.19 % and 0.47–0.75 %), the value at 50 mm/h is printed (by hand 0.74–1.2 %), and the guard test fails, naming the effect, if a change of the blade, the rain's levels or the hover takes a mean-rate value over 1 %

#### Scenario: The unevenness is under a tenth of the own wake's
- **WHEN** the large drops' shot thrust below 4 Hz is computed at 50 mm/h
- **THEN** it is under 10 % of the own wake's thrust σ (5.6 % by hand)

#### Scenario: The storm's difference is printed
- **WHEN** the rain bench flies the Severe thunderstorm and Sunny with 1 kg and with 3 kg, in a hover and in a 20 m/s cruise, at the storm's lowest, mean and top rates
- **THEN** it prints the throttle and current difference flown, and beside it the props' computed share, labelled as not flown

### Requirement: The step stays deterministic and inside its budget
The air and the pack SHALL use only IEEE basic operations and `DetMath`, SHALL draw nothing from any stream, SHALL allocate nothing in steady state, and SHALL add less than 1 µs to the step.

#### Scenario: Replay and allocations
- **WHEN** a Frost flight on cold-soaked packs is logged, replayed headlessly and probed for allocations
- **THEN** every state matches bit for bit and no step allocates

#### Scenario: The step's cost
- **WHEN** the phase timer runs the heavy flight on AC, with the power mode printed, with and without the cell block
- **THEN** the propulsion phase's median differs by less than 1 µs
