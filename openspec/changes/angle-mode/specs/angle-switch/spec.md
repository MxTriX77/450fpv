# Spec Delta

## Purpose

Binding the ANGLE switch in Calibrate and carrying it to the flight (D-196): the pilot flips the switch and the app finds which channel or button it is and which position is on, keeps it with the calibration profile, and reads it on the input thread with every radio report.

## ADDED Requirements

### Requirement: Calibrate binds the ANGLE switch by flipping it
Calibrate SHALL show an ANGLE row with what it is bound to, its live state, Bind and Unbind. Bind SHALL take the one free channel or button that moves by at least a quarter of its range and then stays within 2 % of its range for 0.2 s, never a stick of the profile, never the arm or the restart switch. For a channel it SHALL record the on position and the rest position, and the switch SHALL read on while the channel is within half their distance of the on position, extended to the axis's end when the on position lies in the outer quarter of the range. For a button it SHALL read on while the button is as it was at the bind.

#### Scenario: A two-position switch
- **WHEN** Bind is pressed and a two-position switch on channel 6 is flipped from 172 to 1811 and left there
- **THEN** ANGLE is bound to channel 6 within 0.3 s of the switch settling, reads on at 1811 and at 2047, and off at 172

#### Scenario: A three-position switch's middle
- **WHEN** Bind is pressed and a three-position switch on channel 7 is moved from 172 to its middle, 992, and left there
- **THEN** ANGLE reads on at 992, off at 172 and off at 1811

#### Scenario: A three-position switch's end
- **WHEN** Bind is pressed and the same switch is moved from 172 through the middle to 1811 without resting 0.2 s in the middle
- **THEN** ANGLE reads on at 1811 and off at 992 and at 172

#### Scenario: A button
- **WHEN** Bind is pressed and a radio that sends its switches as buttons has button 3 pressed and held
- **THEN** ANGLE is bound to button 3 and reads on only while it is pressed

#### Scenario: A stick or a slider is not a switch
- **WHEN** Bind is pressed and the pilot moves the right stick to its end, or turns a slider slowly through half its range without stopping
- **THEN** nothing is bound

#### Scenario: Noise is not a switch
- **WHEN** Bind is pressed and every free channel jitters by 1 % of its range for 10 s
- **THEN** nothing is bound, and after 5 s the row shows the help for a switch the radio sends on no channel

#### Scenario: The arm switch is refused by name
- **WHEN** Bind is pressed and the arm switch is flipped
- **THEN** nothing is bound and the row says that it is the arm switch, with its channel, and asks for another; the restart switch likewise

#### Scenario: Rebind and unbind
- **WHEN** ANGLE is bound to channel 6 and Bind takes channel 7, and then Unbind is pressed
- **THEN** the binding is channel 7 after the first and none after the second, and each is saved at once

#### Scenario: No radio, no profile
- **WHEN** Calibrate is opened with no radio connected, or with a radio and no calibration profile
- **THEN** the row says to connect the radio, or to calibrate it first, and Bind cannot be pressed

### Requirement: The binding is kept with the calibration profile
The ANGLE binding SHALL be saved in the active calibration profile in the user's profile folder and restored at the next launch. A profile saved before this change SHALL load with no ANGLE switch. A new calibration of the same device SHALL keep the last profile's ANGLE binding when its channel is still free.

#### Scenario: It survives a restart
- **WHEN** ANGLE is bound, the app is closed and opened again
- **THEN** the row shows the same binding and its live state without a new bind

#### Scenario: An old profile
- **WHEN** a profile file written before this change is loaded
- **THEN** it loads with its sticks, arm and restart switches as before and ANGLE unbound

### Requirement: The flight reads the switch with every report
In flight the stick sample SHALL carry the ANGLE switch's state from the binding's window on every radio report, stamped as the sticks are, on the input thread. A lost radio's failsafe sample SHALL carry it off. With no binding it SHALL be off. The mode is on while the switch is on, with no latch in the app.

#### Scenario: Flip to mode
- **WHEN** the bound switch is flipped on in flight
- **THEN** the first stick sample stamped after the report that shows it carries ANGLE on, and the step record's switch bit is set from the step that takes that sample

#### Scenario: On at launch
- **WHEN** a flight starts with the bound switch already on
- **THEN** the first sample carries it on; arming is not refused for it

#### Scenario: A momentary button
- **WHEN** ANGLE is bound to a button that is pressed for 2 s in flight
- **THEN** the samples carry it on for those 2 s and off after

#### Scenario: The radio is lost
- **WHEN** the radio is unplugged with the switch on
- **THEN** the failsafe sample carries it off, and after the radio returns the next report's state is carried

#### Scenario: The reader allocates nothing
- **WHEN** 10 000 reports are mapped with a binding
- **THEN** the map allocates 0 B
