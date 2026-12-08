# Spec Delta

## Purpose

The pilot's asks of 2026-12-07 (D-149, D-150, D-151): blades strike a floor overhead, the cargo range with the drone's weight, swifter rates and an earlier liftoff; and the start's follow-ups: the next flight built off the frame, and the contact fixes of model 112.

## ADDED Requirements

### Requirement: A blade that reaches a floor overhead strikes it
A rotor blade that reaches any shape above the drone, a floor's underside included, SHALL strike it as it strikes a wall: contact force and torque on the airframe, load on the motor, damage to the blade, and a logged event.

#### Scenario: Rolling a side's props up to the floor strikes
- **WHEN** a drone with 1.5 kg of cargo hovers under a house's floor with the bottle against the floor's underside and rolls 20° left, then 20° right
- **THEN** each time the raised side's blades strike the floor: blade-strike events are logged for those rotors, their blade damage grows, the airframe's rates show the strike's kick, and no blade is ever above the floor's underside

#### Scenario: The pilot's flight strikes on replay
- **WHEN** the pilot's flights under a floor are replayed from their own inputs
- **THEN** the one lean past about 16.8° with the bottle on the floor (1.7 kg) carries blade-strike events on both raised blades, which carve and break; no shallower lean brings a blade to the floor

### Requirement: The setup's cargo runs 0.8 to 3.0 kg beside the drone's weight
The setup SHALL offer a payload of 0.8–3.0 kg in 0.1 kg steps and SHALL show beside it that the drone without cargo is about 3.8 kg.

#### Scenario: The range and the label
- **WHEN** the setup opens with a saved payload of 0.0 kg, then 3.4 kg
- **THEN** it shows 0.8 kg, then 3.0 kg, the slider and buttons reach no further, and the label reads the drone's weight

#### Scenario: The label tells the truth
- **WHEN** the mass build is summed without cargo, with half the line and with a full spool
- **THEN** both lie within 3.8 ± 0.2 kg

#### Scenario: 3 kg flies
- **WHEN** the drone hovers with 0.8, 1, 2 and 3 kg of cargo on a full pack
- **THEN** each hovers, and the thrust-to-weight and hover command are printed for each

### Requirement: Swifter default rates and an earlier liftoff
The player's default rates SHALL be roll and pitch 50 / 250 °/s with expo 0.45 and yaw 90 / 300 °/s with expo 0.20, and the default throttle curve SHALL lift a drone with 2 kg of cargo off at about 35 % stick. A saved settings file SHALL take the new defaults for every value equal to a past default and keep every value the pilot changed.

#### Scenario: Liftoff at about 35 %
- **WHEN** a drone with 2 kg of cargo on a full pack, in calm air on flat ground, is given a slowly rising throttle stick
- **THEN** it leaves the ground at 35 ± 3 % stick, and the stick at liftoff and hover is printed for 0.8, 1, 2 and 3 kg

#### Scenario: A saved file follows
- **WHEN** a saved file holds the old default rates and the throttle 65/43, and another holds a roll rate the pilot changed
- **THEN** the first reads with every new default, and the second keeps its roll rate and takes the rest

### Requirement: The next flight is built off the frame
R, Restart, the restart switch and Fly SHALL build the next flight (its world, wind and core) on a worker thread while the picture keeps drawing, SHALL show "Starting the flight" meanwhile, and SHALL hand the new flight over in one frame; its step records SHALL equal those of the same flight built in one go.

#### Scenario: R does not freeze the picture
- **WHEN** the pilot presses R in the Severe thunderstorm, then R again while it starts
- **THEN** frames keep coming while the next flight builds, the hint shows, the second R builds nothing more, and the flight's step records equal the same flight built in one go

#### Scenario: A failed build keeps the last flight
- **WHEN** the next flight's build throws
- **THEN** the last flight stays, and the failure is shown and logged

### Requirement: A touch by a hair carries a hair's force
A part's capsule touching the ground SHALL carry its contact force by its sphere's depth, continuous from zero.

#### Scenario: No jump at the first touch
- **WHEN** a part is lowered onto the ground in 10 µm steps
- **THEN** the contact force rises from 0 by about 2 N per 10 µm, with no jump (model 111 jumped by 51.3 N)

### Requirement: The soil damps a gripped tip's shaft
A leg tip gripped in soil SHALL be damped over its buried shaft by the soil's damping (c_s·πD·z_e), so a refused start comes to rest instead of rocking.

#### Scenario: A refused start on soft mud rests
- **WHEN** a start on soft mud is refused by the rest check and settles by its own physics
- **THEN** it rests within about 1.3 s
