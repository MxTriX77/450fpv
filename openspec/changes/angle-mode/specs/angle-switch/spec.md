# Spec Delta

## Purpose

Binding the ANGLE switch in Calibrate and carrying it to the flight (D-196): the pilot flips the switch and the app finds which channel or button it is and which position is on, keeps it with the calibration profile, and reads it on the input thread with every radio report.

## ADDED Requirements

### Requirement: Calibrate binds the ANGLE switch by flipping it
Calibrate SHALL show an ANGLE row with what it is bound to, its live state, Bind and Unbind. After Bind the app SHALL find the one free channel or button that settles (within 2 % of its range for 0.1 s) a quarter of its range or more from where it last settled, never a stick of the profile, never the arm or the restart switch, and never a channel that moves together with one of those two (within 0.1 s of it). Where it settled SHALL be on and where it was off. The switch SHALL read on while the channel is within a quarter of the distance between the two of the on position, extended to the axis's end when the on position lies in the outer quarter of the range; a button SHALL read on while it is as it is at its on position. Two limits SHALL be told only when they matter: that a middle position needs one of channels 5 to 8, in the help after 5 s with nothing moving and under the row when a button is bound as on while released; and that ANGLE cannot share the arm switch's channel, in that switch's refusal.

#### Scenario: A two-position switch
- **WHEN** Bind is pressed and a two-position switch on channel 6 is flipped from 172 to 1811
- **THEN** within 0.2 s the page reads "Channel 6. ANGLE is ON now.", and ANGLE reads on from 1401 to 2047, and off at 172 and at 1400

#### Scenario: A three-position switch's middle
- **WHEN** Bind is pressed and a three-position switch on channel 7 is moved from 172 to its middle, 992, and left there
- **THEN** ANGLE reads on from 787 to 1197, and off at 172, at 786, at 1198 and at 1811

#### Scenario: A three-position switch's end
- **WHEN** Bind is pressed and the same switch is moved from 172 to 1811 without settling in the middle
- **THEN** ANGLE reads on from 1401 up, so the middle at 992 is off with 409 counts to spare, and off at 172

#### Scenario: A button
- **WHEN** Bind is pressed and a radio that sends its switches as buttons has button 3 pressed
- **THEN** the page reads "Button 3. ANGLE is ON now." and ANGLE reads on only while it is pressed

#### Scenario: Nothing moves
- **WHEN** Bind is pressed with the wanted switch already on at 1811 and nothing moves for 5 s
- **THEN** the page first says to flip an already-on switch off and back on, and then gives the help for a switch the radio sends on no channel

#### Scenario: A three-position switch on a button channel
- **WHEN** a three-position switch mixed onto channel 9 of a TX12 in joystick mode is moved from its low end to its middle, or from its high end to its middle
- **THEN** in the first the radio sends no change, and after 5 s the help says that a middle position needs one of channels 5 to 8; in the second it is found as a button that is on while released, its low end reads on too, and once it is bound the line under the row says the same

#### Scenario: A stick or a slider is not a switch
- **WHEN** Bind is pressed and the pilot moves the right stick to its end, or turns a slider slowly through half its range without stopping
- **THEN** nothing is found

#### Scenario: A slider left half-way
- **WHEN** Bind is pressed and a slider is turned quickly through half its range and left there
- **THEN** it is found as a switch is, and the page's channel, its state and Cancel are enough: nothing is saved before OK

#### Scenario: A small move is not a switch
- **WHEN** Bind is pressed and a free channel moves by 511 of its 2047 counts, just under a quarter, and stays there
- **THEN** nothing is found; at 512 it is

#### Scenario: Noise is not a switch
- **WHEN** Bind is pressed and every free channel jitters by 1 % of its range for 10 s
- **THEN** nothing is found, and after 5 s the page shows the help for a switch the radio sends on no channel

#### Scenario: The arm switch is refused by name
- **WHEN** Bind is pressed and the arm switch is flipped
- **THEN** nothing is found and the page says that it is the arm switch, with its channel, and asks for a switch on another, also when the switch has a third position; the restart switch likewise

#### Scenario: A channel that moves with the arm switch
- **WHEN** Bind is pressed and the arm switch, which the radio also mixes onto channel 6 or onto a button, is flipped on and off
- **THEN** nothing is found and the page names the arm switch as above, so arming can never switch ANGLE on; the restart switch likewise

#### Scenario: Rebind and unbind
- **WHEN** ANGLE is bound to channel 6 and Bind and OK take channel 7, and then Unbind is pressed
- **THEN** the binding is channel 7 after the first and none after the second, and each is saved at once

#### Scenario: The restart switch takes its channel
- **WHEN** ANGLE is bound to channel 6 and the restart switch is then bound to channel 6
- **THEN** ANGLE is unbound, so one flip never does both; bound to any other channel, the restart switch leaves ANGLE as it was

#### Scenario: No radio, no profile
- **WHEN** Calibrate is opened with no radio connected, or with a radio and no calibration profile
- **THEN** the row says to connect the radio, or to calibrate it first, and Bind cannot be pressed

### Requirement: The pilot confirms which way round it is
A flip on and the flip off of a switch that was already on look the same, and no timing tells them apart. So once the switch is found the page SHALL stay, SHALL show its channel or button and whether ANGLE is on or off now, from every report as the switch is flipped, and SHALL offer OK, Reverse and Cancel. Reverse SHALL swap on and off: where the page reads on, the other position becomes on; where it reads off, the position the switch is in becomes on, a three-position switch's third position too. Nothing SHALL be saved before OK, and Cancel SHALL keep the binding there was.

#### Scenario: The state follows the switch
- **WHEN** the switch found on channel 6 is flipped to 172, and to 1811 again
- **THEN** the page reads "Channel 6. ANGLE is OFF now." and "Channel 6. ANGLE is ON now." from the first report that shows each

#### Scenario: Already on, flipped off and on again
- **WHEN** the switch was already on at 1811 when Bind was pressed, is flipped to 172 for 0.2, 0.5, 0.9, 1.1 or 2.0 s and back to 1811
- **THEN** the page reads OFF with the switch on; after Reverse it reads ON, and ANGLE reads on from 1401 up and off at 172

#### Scenario: Flipped on and straight back off
- **WHEN** the switch is flipped on for 0.11, 0.3, 0.9 or 1.1 s and back off, as the restart switch is bound
- **THEN** the page reads OFF with the switch off, and ANGLE reads on from 1401 up with no Reverse

#### Scenario: A button tapped, not held
- **WHEN** a momentary button, on a button's channel or on channel 6, is pressed for the same times and let go
- **THEN** the page reads OFF with it released, and ANGLE reads on only while it is pressed, with no Reverse

#### Scenario: Paused in the middle
- **WHEN** a three-position switch on channel 7 is moved from 172 to 992, rests there for 0.11, 0.5 or 1.1 s, and goes on to 1811
- **THEN** the page reads OFF at 1811; after Reverse it reads ON there, and ANGLE reads on from 1606 up and off at 992 and at 172

#### Scenario: Reverse twice
- **WHEN** Reverse is pressed twice, with the switch in either position
- **THEN** the page and the window are as they were before the first

#### Scenario: Cancel keeps the old binding
- **WHEN** ANGLE is bound to channel 6, Bind finds channel 7, Reverse is pressed and then Cancel
- **THEN** ANGLE is still bound to channel 6, as saved

### Requirement: The binding is kept with the calibration profile
The ANGLE binding SHALL be saved in the active calibration profile in the user's profile folder and restored at the next launch. A profile saved before this change SHALL load with no ANGLE switch. A new calibration of the same device SHALL keep the last profile's ANGLE binding when its channel is still free. A damaged ANGLE entry SHALL read as no ANGLE switch and SHALL cost the profile nothing else.

#### Scenario: It survives a restart
- **WHEN** ANGLE is bound, the app is closed and opened again
- **THEN** the row shows the same binding and its live state without a new bind

#### Scenario: An old profile
- **WHEN** a profile file written before this change is loaded
- **THEN** it loads with its sticks, arm and restart switches as before and ANGLE unbound

#### Scenario: A damaged entry
- **WHEN** a profile's ANGLE entry lacks a value, holds one of the wrong kind or out of range, or names a stick's, the arm's or the restart's channel
- **THEN** the profile loads with its sticks, arm and restart switches, and the row reads "not set"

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
