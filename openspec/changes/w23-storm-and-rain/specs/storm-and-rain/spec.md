# Spec Delta

## Purpose

The pilot's feedback on the rain build (D-144, D-145, D-146): the lens's water washed off and splattered by computed physics, rain visible in the air, and the Severe thunderstorm.

## ADDED Requirements

### Requirement: The air and the manoeuvres drive water off the lens
A drop on the lens SHALL be driven by the air's shear at the lens and the force in the lens's frame against its adhesion, with the shear computed for a vertical lens at the camera's 0° uptilt at the flight's relative airspeed, so drops are shed or run back as the published physics gives.

#### Scenario: Speed clears the lens
- **WHEN** a lens wet from a hover is flown at speed
- **THEN** the drops whose adhesion the computed forces exceed slide off, and the lens holds less standing water than in the hover, by the computed amounts

#### Scenario: Small drops hold on longer
- **WHEN** drops of different sizes sit on the lens at the same airspeed
- **THEN** the smaller drops, whose adhesion the computed shear does not exceed, stay while the larger ones shed

#### Scenario: The storm wets the lens more often
- **WHEN** the same flight is flown in Rain and in the Severe thunderstorm
- **THEN** drops reach the lens more often in the storm, by its computed rate and wind

#### Scenario: A sharp yaw or roll moves the drops
- **WHEN** a wet lens is flown through a sharp yaw or roll
- **THEN** the drops whose frame force exceeds their adhesion move, as the computed forces give

#### Scenario: The flight is unchanged
- **WHEN** the goldens are flown
- **THEN** every hash matches: the lens never feeds back into the flight

### Requirement: Impacts on the lens follow drop-impact physics
A drop reaching the lens SHALL deposit, spread, splash or rebound by its impact numbers (its size and its speed normal to the glass), from published drop-impact physics, with arrivals computed for a vertical lens: a splash loses the published ejected share as droplets that leave the glass, a lamella wider than the glass leaves only its share over it, and what stays gathers into a drop at the published receding speed.

#### Scenario: Fast impacts splash
- **WHEN** drops reach the lens at the relative speeds of forward flight
- **THEN** impacts above the computed splash threshold lose the computed share of their water, a lamella that passes the glass's edge leaves only the glass's share, and slower impacts deposit whole

#### Scenario: A later impact carries standing water off
- **WHEN** a large drop strikes a glass that holds standing water
- **THEN** its lamella carries the computed share of that water with it, and what passes the glass's edge is lost

#### Scenario: A splat gathers
- **WHEN** an impact leaves a sheet over the glass
- **THEN** the sheet recedes at the published speed into one drop, its water unchanged

#### Scenario: A repellent glass rebounds
- **WHEN** a drop strikes a glass that water recedes from at over the published rebound angle
- **THEN** the drop leaves whole

### Requirement: Water left on the lens fades
A drop the forces do not move SHALL lose its water by evaporation at the rain's humidity, by published mass-transfer laws for a drop in still air and under the air's shear at the lens, and a trail's film likewise, so no drop stays for ever.

#### Scenario: The stubborn drops fade
- **WHEN** a small drop sits pinned on the lens
- **THEN** it shrinks and is gone at the published law's time, sooner in flight than in still air, and a larger drop lasts longer

### Requirement: Rain is visible in the air
The falling drops in front of the camera SHALL be drawn from the flight's rain rate and drop spectrum, carried by the flight's wind, each drop's look following from its size, distance, speed relative to the camera, the camera's exposure and the scene's light by a published method, through the analog feed.

#### Scenario: Sunny draws no rain
- **WHEN** a flight is Sunny
- **THEN** no drop is drawn in the air

#### Scenario: Faster flight changes the streaks
- **WHEN** the same rain is flown in a hover and in forward flight
- **THEN** the drops' streaks change by the computed relative velocity and exposure

### Requirement: The Severe thunderstorm's wind
The Severe thunderstorm SHALL keep Severe rain's rain and add a storm wind on top of the chosen wind, its mean 3 m/s stronger and its gusts up to 7 m/s, with bursts, lulls, half-strength spells and turns of direction timed and correlated as published thunderstorm records give, from seeded named streams, every draw logged and replayable.

#### Scenario: The storm stays inside the bounds
- **WHEN** a long storm flight is replayed and its wind sampled at the drone
- **THEN** the mean exceeds the chosen wind's by 3 m/s, no gust exceeds the bound, and the bursts, lulls and turns occur at the published rates

#### Scenario: Old names still read
- **WHEN** a saved setup or a log names "SevereRain"
- **THEN** it reads as the Severe thunderstorm's rain, and the old log still replays bit for bit on its own model

### Requirement: Each flight draws its lens
Each flight SHALL draw its lens as bare glass or a water-repellent coating at a drawn wear, from the flight's seed in the lens's own stream, with the coating's angles and hysteresis from published measurements; the draw SHALL be logged and replayable, and the lens's water and its drawing SHALL follow the drawn angles.

#### Scenario: A coated lens sheds beads at speed
- **WHEN** a flight's lens is drawn coated and flown at the speeds the published shedding gives
- **THEN** beads run off the lens, and a bare lens at the same speed keeps its small drops

#### Scenario: Steep drops draw a dark rim
- **WHEN** a drop's edge is steeper than total internal reflection allows
- **THEN** its rim is drawn dark by the computed reflection, and a bare lens's flat caps draw no rim

#### Scenario: A bead is drawn as its sphere
- **WHEN** a drop on a coated lens stands past a hemisphere
- **THEN** each ray of the pupil meets the bead's sphere by Snell's and Fresnel's laws: the scene through its middle gathered from 41° around, upside down where the bead is larger than the pupil, and the rays from the dry glass under its overhang crossing it

#### Scenario: A bare lens draws as before
- **WHEN** a flight's lens is bare glass
- **THEN** its map's texels and the lens pass's compiled code are the ones before steep drops were drawn, and its pictures are the same byte for byte

