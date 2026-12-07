# Spec Delta

## Purpose

The pilot's flights on the w23 build (D-148): the start at rest, the build's balance, the lens's sheets, and restart from anywhere.

## ADDED Requirements

### Requirement: The start is a rest state
A flight SHALL start at rest on everything that reaches the ground, the pose found by a solve that cannot run away and used only if the step's own forces balance it; otherwise the drone SHALL settle by its own physics before t = 0 and the log SHALL say why. The fiber's launch SHALL never throw.

#### Scenario: A storm start does not kick
- **WHEN** a legs-on flight starts on saturated sod in the Severe thunderstorm, unarmed
- **THEN** no shape is below the ground beyond its rest compression at step 0, and in two seconds the pose moves less than 0.1° and 0.5 mm with no leg or impact event

#### Scenario: Restarts never fall or throw
- **WHEN** R is pressed thirty times in the Severe thunderstorm at a start point
- **THEN** every flight starts at rest and none throws

### Requirement: The balance goes any way
The nominal centre of mass SHALL sit on the rotors' centre at every payload and spool fill, the canister SHALL hang as photo W shows, and the per-flight balance draw SHALL put the centre of mass ahead or behind, left or right, in equal shares.

#### Scenario: A liftoff tilts any way, more in the storm
- **WHEN** 200 seeds lift off hands off on the start's surface
- **THEN** about half tilt nose-down and about half right side down, and the tilt's spread grows from Sunny to Rain to the storm

### Requirement: A flooding sheet runs
A sheet a flooding raindrop leaves on the lens SHALL move as a film while its line recedes, so on a vertical lens its water gathers against its lower line.

#### Scenario: The middle clears in still air
- **WHEN** a raindrop wider than the glass floods a vertical bare lens in still air
- **THEN** the drop it leaves rests below the axis on its lower line (1.3–1.8 mm below for 1.9–4 mm³, on the sheet's mean thickness, assumed), not on the axis

#### Scenario: Forward flight carries it to the rim
- **WHEN** the same flood happens in forward flight, with the air sweeping down the glass
- **THEN** the air's shear carries the drop to the lens's lower rim (the w24 flight 18 replay: over 50 % of the picture for under 0.5 s)

### Requirement: Restart from anywhere
The radio's restart switch SHALL be bindable in Calibrate with its live value shown, SHALL be read on every radio report, and SHALL restart, like R, from flight, pause and the summary, once per press; a start that fails SHALL show its error and keep Restart available.

#### Scenario: A tap restarts from the summary
- **WHEN** the bound switch is tapped for 100 ms while the summary is up
- **THEN** one new flight starts
