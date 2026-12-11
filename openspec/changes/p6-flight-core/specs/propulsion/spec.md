## ADDED Requirements

### Requirement: A Betaflight 4.5 flight controller in acro
The controller SHALL mirror Betaflight 4.5 (D-023): ACTUAL rates, the throttle curve (`thr_mid`, `thr_expo`), deadband, RC smoothing, feedforward, PID with Betaflight's scaling, D min, I-term relax and throttle boost, in acro only with no self-levelling. It SHALL run at its real 4 kHz, sub-stepped deterministically inside the 1 kHz step, and read its settings from one record named by Betaflight CLI names. The defaults SHALL be the pilot's profiles (D-023) and the real builder's PIDs (roll 65/20/70, pitch 60/20/65, yaw I 30), flown without airmode (the pilot, D-086) as Betaflight 4.5 flies it off: below half throttle the mixer keeps 0.5 + throttle of the PID mix and still lifts the collective off idle, and under `min_check` the I term is held at zero; airmode SHALL stay a switch (the compared variant). The failsafe SHALL be Betaflight's DROP (no return-to-home, D-086), started only by the line's break: a picture lost on the fiber leaves the pilot's sticks reaching the controller.

#### Scenario: Without airmode zero throttle halves the mix and holds no I
- **WHEN** the armed controller at zero throttle meets a held rate error (100 °/s of roll for 0.5 s), once without airmode and once with it (activated past its 25 % start)
- **THEN** without it the I term is zero and the motors' spread is half the mix's (within 1e-6), not none; with it the I term winds and the whole mix is delivered

#### Scenario: A video loss keeps control; only a break ends it
- **WHEN** the line's link margin is under the receiver's threshold from the first step (the picture lost) while the pilot climbs to 1.5 m, and then the sharp reverse's disc cuts the line with the picture still lost
- **THEN** in the first flight no failsafe starts, the drone stays armed and ends within 0.2 m of the pilot's target; in the second, from the break no stick reaches the controller and stage 2's DROP disarms it

#### Scenario: ACTUAL rates as Betaflight computes them
- **WHEN** the rate curve is evaluated at stick positions 0, 0.25, 0.5, 0.75 and 1 for the default settings
- **THEN** each setpoint equals Betaflight 4.5's ACTUAL formula within 0.1 °/s

#### Scenario: The builder's PIDs hold a stable loop
- **WHEN** the drone at nominal mass takes a 200 °/s roll-rate or pitch-rate step at hover throttle through the builder's whole gyro and D-term filter chain (D-045)
- **THEN** the rate stays within 5 % of the setpoint for good inside the first second (measured from 0.23 s roll, 0.22 s pitch), its last second's mean is within 5 % and its peak to peak is under 10 °/s, so no oscillation is sustained (measured 4.8 and 5.7 °/s), and its overshoot stays in the regression band 20–35 % (measured 29.2 % roll, 26.5 % pitch: the chain's phase lag, its LPFs, notches, RPM filter and dynamic notch adding about 17 points), inside it across the ESC's command lag of 0.2–0.7 ms (28.7–30.0 % roll) and past it at design 5's assumed 5 ms (40.9 %), while the plant and the PIDs without the chain overshoot by less than 25 % (measured 11.2 and 10.3 %). The band was 30–45 % on that assumed 5 ms lag; `p7b-airframe` 1.0 derived the ESC's lag from the DShot frame, the PWM and the winding's L/R (about 0.4 ms) and re-stated it

### Requirement: The builder's filter chain and sag compensation
The controller SHALL filter the gyro and the D term as Betaflight 4.5 does on the builder's profile (D-045, `fc-profiles.md` §1), in Betaflight's order at each 4 kHz loop: the gyro's two 8 kHz samples through LPF2, the RPM filter's notches on the motors' speeds (bidirectional DShot), the gyro notch, the dynamic LPF1, and the dynamic notch on Betaflight's sliding DFT; then the D term's notch and its two lowpasses. So the loop carries the real chain's phase lag. It SHALL compensate battery sag as Betaflight 4.5's `vbat_sag_compensation` does, off by default (fc-profiles §2's sim column). The log SHALL carry the chain's outputs: the filtered gyro, the D term's input, the dynamic notches' centres, the throttle the dynamic lowpasses follow, the sag filter's volts and the cell count. The filters' delay lines stay in the controller and are rebuilt by re-running the flight from its start, so a replay stays bit for bit (D-045).

#### Scenario: Each filter as Betaflight computes it
- **WHEN** each filter of the builder's chain is evaluated at three frequencies, and the gyro's and the D term's chains at 10, 25 and 45 Hz
- **THEN** each filter's response is that of Betaflight 4.5's coefficients within 1e-6 (complex), each biquad lowpass is −3.01 dB and −90° at its cutoff, and each chain is the product of its sections within 1e-6 (measured phase lag at 10 Hz: the gyro 10.6 ms, the D term's input 18.8 ms)

#### Scenario: Sag compensation holds the hover throttle
- **WHEN** `vbat_sag_compensation` is 100 and the loaded drone (L6) hovers on packs from full down to 20 % charge
- **THEN** the hover stick spans less than 2 % (measured 1.19 %), where without compensation the sagging packs need more throttle by over 5 % (measured 22.2 %)

### Requirement: An X mixer that saturates honestly
The mixer SHALL map collective, roll, pitch and yaw to four motor commands for an X quad as Betaflight 4.5's does: limit the PID sums, scale the mix into range, then desaturate the collective so that no motor clips, so that yaw saturates first, as on the real drone (K§5.3). A saturation is what the mix's range and the PID-sum limits take; without airmode the attenuation below half throttle is the authority Betaflight sets, not a saturation.

#### Scenario: Yaw saturates first and the collective yields
- **WHEN** the wind clip's maximum yaw and roll demands (288 and 412 °/s², wind.md §5.5) are set against the nominal drone's full thrust, and full yaw is commanded at mixer throttles from 0.45 to 0.85
- **THEN** yaw runs out of mix past a collective of about 0.81 of full thrust and roll only past about 0.98 (K§5.3's 0.72 re-derived with κ = 0.0144 m and a fixed yaw moment; full thrust at the ESCs' 40 A limit), and above a mixer throttle of about 0.625 (1 less the yaw P term's 0.375 of the mix) the collective delivered falls below the commanded one while yaw, roll and pitch keep their authority, with a MixerSaturation event naming the collective

### Requirement: ESC, motor and rotor
Each rotor SHALL follow its command through an ESC filter and the motor's first-order lag, a DC motor whose lag follows from its resistance, its rotor's inertia and the prop's load, updated without transcendental functions, and produce thrust T = k_T·n² and torque Q = κ·T with k_T and κ from `drone.json`'s prop, varying with rpm as its measured table says (κ = 0.01787 m at 9,000 rpm, derived from T-MOTOR's measured rows of the HQProp 10×5×3, D-174; the APC 10x4.5MR's 0.0144 m until model 120). The thrust SHALL be derated by the axial inflow through the tilted disc from momentum theory, never by a flat factor (PHB-03), the inflow being each hub's velocity through the air (the wind at the hub taken off). Each ESC SHALL hold its motor's current at `drone.json`'s current limit while it drives (the policy of task 1.5: the motor's published 40 A as the ESC's current protection), logging when it begins and ends. On a disarm each ESC SHALL do with its spinning motor what its firmware does on Betaflight's DShot 0 (`drone.json`'s `esc_disarm`, task 1.6c): the class's BLHeli_S stays in its run loop at zero power, its complementary PWM shorting the active phases, so the motor brakes as the DC motor at zero duty with no supply current, until its firmware's minimum speed, and then coasts: brake on stop is off (D-086), as BLHeli_S's and Bluejay's defaults have it, so past the run loop a disarmed motor freewheels; brake on stop and Bluejay are compared variants.

#### Scenario: A disarm brakes the motors
- **WHEN** every motor runs at the hover's duty and the drone is disarmed
- **THEN** each rotor slows as the shorted DC motor (J·ω̇ = −Ke²/R·ω − Kt·I0 − Q) to within 1.5 ms at half and a tenth of its speed, the packs supply no current while it brakes, the rotor coasts on its friction once below the firmware's minimum speed (about 1220 eRPM for BLHeli_S, 1330 for Bluejay), and the freewheeling ESC of model 38 (the known-wrong) keeps half its speed for more than 1.5 times as long

#### Scenario: With brake on stop off a disarmed motor freewheels past its run loop
- **WHEN** 400 ms after a disarm from the hover's duty (every ESC past its run loop) every rotor is spun to 300 rad/s, as the air spins a windmilling prop
- **THEN** with brake on stop off each rotor slows as model 38's freewheel does, bit for bit, keeping over 0.8 of its speed for 50 ms, where brake on stop (the known-wrong for D-086) holds it under half that

#### Scenario: The ESC holds the motor at its current limit
- **WHEN** every ESC steps from idle to full duty on a full pack
- **THEN** no motor's current passes 40 A, an ESC without a limit draws over 1.5 × that in the spin-up, and a CurrentLimit event names each ESC as it begins to hold

#### Scenario: The motor's lag is its physics
- **WHEN** one motor's duty steps by 0.02 near idle, at hover and near full (below the current limit)
- **THEN** its speed reaches 63 % of the change within τ_m + τ_esc ± 10 %, with τ_m = J / (Kt·Ke/R + ∂Q/∂ω) from `drone.json` (about 40 ms at hover, inside design 5's 40–60 ms), and never within one step

#### Scenario: Hover and liftoff as the real drone
- **WHEN** the drone is held at a hover through the Betaflight throttle path at its nominal 4.8 kg and loaded at 6.2 and 6.5 kg, on a full and a half pack
- **THEN** the loaded drone lifts off between 50 and 65 % motor power (pilot: about 62 % on a real heavy quad), at 6.2 kg on both packs and at 6.5 kg on the full one, and the maximum total thrust is the motor model's steady state at full duty within 1 % (derived from n_max on the published bench and the prop's table, held at the ESCs' 40 A limit: about 11.9 kgf on a full pack, inside K§5.3's 9.0–12.5 kgf; 14.2 kgf with no limit)

#### Scenario: Fast flight loses thrust to inflow
- **WHEN** the drone holds 25 m/s level with its disc tilted 22.7°
- **THEN** the axial inflow through the disc is 9.6 m/s within 10 %, and the available thrust is momentum theory's at that inflow within 10 % (PHB-03), where design 5's assumed linear derate misses by more

### Requirement: Battery sag
Two packs SHALL supply the motors with a loaded voltage V = n_s·(OCV(SoC) − I_cell·R_cell), with R_cell and n_s from `drone.json` (6S4P at 12 mΩ a cell under load, assumed: 18 mΩ for the pack, set by `p5-drone`). The state of charge SHALL be integrated over the flight, and the motors' maximum speed SHALL follow V.

#### Scenario: A full-collective pull on a sagged pack
- **WHEN** full collective is held for 3 s at 20 % state of charge
- **THEN** the loaded pack voltage is V = n_s·(OCV(SoC) − I_cell·R_cell) within 1 %, and the maximum thrust is the motor model's steady state at that loaded voltage within 1 %, above (V / V_full)² of T_full (the motor's own I·R drop falls with its current)
