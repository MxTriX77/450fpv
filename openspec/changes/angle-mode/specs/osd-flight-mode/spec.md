# Spec Delta

## Purpose

The OSD's flight-mode element once the controller has two modes (D-196): what it reads in ANGLE, what it reads in a failsafe, and that everything else on the OSD stays as it is (D-011, D-057).

## ADDED Requirements

### Requirement: The flight-mode element reads ANGL in ANGLE
The OSD's flight-mode element (row 0, from column 0) SHALL read "ANGL" while the drone is armed and the controller's ANGLE mode is on by its switch, "AIR" while armed otherwise and "DISARMED" while disarmed. It SHALL follow the controller's mode, not the switch, at the OSD's own refresh. While a failsafe's stage 2 forces the mode it SHALL read as it does today, never "ANGL" (Betaflight's order puts "!FS!" above "ANGL", and the sim's OSD draws no "!FS!"). The name "Svinoriz 10 Opto" and the label "! SAFE !" SHALL not change.

#### Scenario: Armed in ANGLE
- **WHEN** the drone is armed and ANGLE is switched on
- **THEN** within two OSD refreshes (1/6 s) row 0 reads "ANGL" from column 0 and the four cells after it that "DISARMED" used are blank

#### Scenario: Back to acro
- **WHEN** ANGLE is switched off while armed
- **THEN** within two refreshes row 0 reads "AIR" as before this change

#### Scenario: Disarmed
- **WHEN** the drone is disarmed with the switch on
- **THEN** row 0 reads "DISARMED"

#### Scenario: No accelerometer
- **WHEN** a flight without an accelerometer is armed with the switch on
- **THEN** row 0 reads "AIR"

#### Scenario: A failsafe's landing
- **WHEN** an AUTO-LAND failsafe's stage 2 forces the mode with the switch off
- **THEN** row 0 reads "AIR" through the landing and "DISARMED" after it, as before this change, and never "ANGL" or "!FS!"

#### Scenario: The rest of the OSD
- **WHEN** the OSD grid of a flight in ANGLE is compared with the same flight's in acro at the same field
- **THEN** only row 0's first eight cells differ, and the feed's font holds the glyphs A, N, G and L
