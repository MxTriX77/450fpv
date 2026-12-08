# Proposal: w26-pid-wobble

**Owner:** physics-engineer · **Reviewers:** tech-artist (the feed's read of the camera's twist), reference-analyst (the clips' band), game-developer (the player's default tune, only if D-TBD-2 chooses it), qa-engineer
Tier: Complex (D-033). Requirements: PHB-03, PHY-07, PHY-09, PHY-10, PHY-24, PHY-25, PHY-26, LOG-01, LOG-02, LOG-03, PLT-04, TST-02, TST-03, TST-06, FEED-01, REAL-01, REAL-03. Decisions: D-TBD-1 to D-TBD-6 (proposed in the design; D-023, D-024, D-045, D-064, D-086, D-106, D-108 stand). VISION: §2 point 4, "when you fly a real drone it always feels random. of course, physics are not random".
Inventory rows it answers or touches (`docs/reviews/loose-ends/part-a.md`): LA-010 (the gyro has no sensor), LA-042 (the props' balance), LA-044 (the blade pass), and, as evidence only, LA-005, LA-012 and LA-038.

## Why

The pilot, 2026-12-08: "we need to introduce video wobbling because of PID - sometimes it happens that it shakes when you fly, sometimes it doesn't. And it's very distinguishable - you won't confuse it for any other kind of FPV image wobble. It's like distortion of image, looks a little bit like propwash when you fall down and then suddenly go max throttle, but still looks somehow different. As always in this project you must calculate for realism."

And the scope's B4: today the controller reads the rigid rate plus the frame's elastic turn through a ramp, with no sensor, so the filter chain has nothing real to filter.

The loop was linearised by hand with the sim's own parameters (the design):
- **The wobble is the roll rate loop itself.** On the builder's PIDs and filters the roll loop crosses unity gain at 6.5 Hz with 24° of phase margin and reaches −180° at 10.8 Hz with 5.8 dB of gain margin (1 kg, hover, a full pack). It rings at 8–10 Hz after every disturbance. Pitch has 1.5–3 dB more margin, yaw 15 dB more.
- **The margin moves with the flight.** Lighter cargo, a fuller pack and high static thrust take it down: 3.3 dB at full throttle with 0.8 kg, 8.3 dB in a 3 kg hover, 9.3 dB in a descent. Betaflight's anti-gravity raises P by 1.2–1.4 times and I by 5–9 times for about 0.1 s after a brisk throttle move.
- **As built it never sustains.** No steady state is unstable, and the hover's own wobble is 0.036° RMS (the sim measures 0.042° above 4 Hz, D-106), under the picture's visible line of 0.088°. That is why the pilot does not see it.
- **The builder's numbers were tuned on 8S.** With the same numbers, an 8S drive has 1.35 times the loop gain of the sim's 6S 900 KV drive near crossover (2.6 dB). On its own aircraft the builder's loop has about 3 dB of margin in a light hover and under 1 dB in a hard punch-out: it wobbles sometimes, as the pilot says. The sim flies the numbers, not the loop.
- **The gyro's own chain is worth 1.2° at 10 Hz,** a quarter of a decibel. The sensor matters for the propwash's size and for a damaged prop's trace, not for whether the wobble exists.

## What Changes
- **The loop's map, measured from the sim's own loop:** a bench and tests that give each axis's crossovers, margins and peak over cargo, throttle state, pack charge and tune, checked against a ring-down. No model change.
- **The gyro is a sensor on the board:** the ICM-42688-P as Betaflight 4.5 sets it (8 kHz, a 258 Hz second-order anti-alias filter, its output filter, its noise from a named stream, its 16-bit codes), reading the board's rate at its own instants, with the plant's ramp and its 0.63 ms gone. The P, D and F terms join the step record. A new model number.
- **The wobble's, the propwash's and the damaged prop's scenarios,** each with a known-wrong: no filter chain, an ideal gyro, a heavy drone.
- **The feed's read of it:** a test that a 10 Hz roll of 0.2° twists a field's rows by 0.22° about a still centre. No shader change.
- **The clips' 6–14 Hz band** against the sim's, locally (Area C).
- **A decision, not a build:** whether the default tune carries the builder's loop gain (D-TBD-2). The bench prints both.

## Non-goals
- Anything drawn: no wobble in the renderer, the feed or the pose. No noise on the pose (PHY-24).
- Tuning a constant until the wobble shows. A miss is a finding about the model or its inputs.
- New aerodynamics. Dynamic inflow (about +5° at 10 Hz, stabilising) is named and left out; the 2-blade rotor's 2/rev hub moment stays with the flapping's own unit (LA-044, A4).
- The contact, battery and temperature work (B1, B2, B3), the arm's one modulus and sourced damping (LA-005, LA-012) and the ESC's low-rpm protection (LA-038): the design says what each does to the loop and takes their values as they land.
- A gyro bias, scale or cross-axis model, a mount for the flight controller, the blade passage over the arms: each is written off with its number (D-TBD-3, D-TBD-4).

## Capabilities
### New Capabilities
- `rate-loop-margins`: the rate loop's margins measured from the flown loop, how they move with the flight, the wobble that emerges where they are thin, and how the feed reads it.
- `gyro-sensor`: the board's gyro as a sensor, what a damaged prop does to it, and the propwash through it.
### Modified Capabilities
- None in the main specs. (`p6-flight-core`'s specs are still in flight; this change adds to its controller without changing its scenarios, apart from the gyro's reading.)

## Impact
- **Sim core:** `Runtime/Flight/GyroSensor.cs` (new), `FlightCore.cs` (the board's rate inside the step, `FlightSetup.Gyro`), `Control/FlightController.cs` and `FilterBank.cs` (the loop takes the sensor's two samples), `StepTrace.cs`, `Log/` (the header's entry, three record fields, the model and format numbers). Every powered golden moves once and is audited case by case; `FlightSetup.Gyro = null` keeps model 112's reading as the kept audit and the known-wrong.
- **Tools:** `flightbench --loop` and `--wobble`, their scenarios and tests, two hand-calculation scripts.
- **Feed:** one test file.
- **Cost:** about 0.5–1.0 µs a step (derived), 0.3–0.5 % of the heavy flight's 193 µs mean step. Zero allocations. IEEE basic operations only; the filters' coefficients come from `DetMath` at the flight's start.
