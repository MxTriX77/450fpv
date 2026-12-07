# Tasks: w25-pilot-asks

## 1. The pilot's asks

- [ ] 1.1 [physics-engineer] **A blade that reaches a floor overhead strikes it** (D-151). Complex. Opus (Fable's limit until 2026-12-08). First the cause: the pilot's flights of 2026-12-07 under a floor, replayed bit for bit, the moments a raised blade meets the floor's underside, and why no strike follows. Then the smallest fix, the scenarios as tests, the goldens audited case by case. Built on w24 1.1 (`--w24-rest`); a new model number after its 111.
- [ ] 1.2 [game-developer, physics-engineer signs off] **The cargo 0.8–3.0 kg and the drone's weight** (D-149). Standard. `FlightChoices` (range, validation, a saved setup brought into range), `SetupScreen` (the slider, the buttons, the label), `drone.json`'s payload range (the sim core 0–3.0 kg), the mass test for the label, and the hover at 0.8, 1, 2 and 3 kg printed.
- [ ] 1.3 [game-developer] **Swifter rates and an earlier liftoff** (D-150). Standard. `FcSettingsStore.PlayerDefault` (the rates; `thr_mid` and `thr_expo` measured on the sim for liftoff at 35 ± 3 % with 2 kg), the settings format's next number with the past defaults table (format 2's rates, throttle 52/50 and 65/43), and the tests in `tools/inputtests`.

## 2. Review and the pilot

- [ ] 2.1 [qa-engineer] **Review** of 1.1–1.3 and w24 1.1 against the scenarios on the merged tip; one Unity EditMode pass.
- [ ] 2.2 [user-review] **The pilot flies**: props strike under a floor; the cargo's range and label; the rates and the liftoff.
