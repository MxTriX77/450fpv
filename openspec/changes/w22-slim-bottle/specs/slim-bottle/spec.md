# Spec Delta

## Purpose

The load is a slimmer bottle (D-127), so under a ceiling the blades come near it and a small lean brings them to it.

## ADDED Requirements

### Requirement: The bottle is slim
The load SHALL be a plain bottle strapped rigidly, lying fore-aft on the upper plate's top, its filled mass the setup's payload, no wider than a researched dense filling makes it within the bottle's length.

#### Scenario: A small lean reaches the floor
- **WHEN** the drone with a 1.5 kg bottle is pressed up under a flat timber floor and leaned in roll
- **THEN** a blade meets the floor at the angle the geometry gives, about 5° against D-050's 16°

#### Scenario: Level, the bottle still touches first
- **WHEN** the drone with a bottle is pressed up level under a flat floor
- **THEN** the bottle touches it and the blades stay clear by the bottle's height over them

### Requirement: The mass follows the bottle's size
The mass build, the contact shapes and the body's silhouette SHALL follow the bottle's size at every payload, and the empty drone SHALL be unchanged.

#### Scenario: The empty drone
- **WHEN** a flight is flown with no payload
- **THEN** its mass build and its log are the ones before this change, bit for bit

#### Scenario: A loaded drone
- **WHEN** a flight is flown with a payload of 1 or 2 kg
- **THEN** its mass is the payload's, and its centre of mass and inertia are the slim bottle's as computed from its size

### Requirement: The drawn bottle is the simulated one
The drawn bottle SHALL have the simulated bottle's length and diameter at every payload.

#### Scenario: The bottle in the flight
- **WHEN** a flight starts with a payload
- **THEN** the drawn bottle's size equals the contact shape's, within 1 mm
