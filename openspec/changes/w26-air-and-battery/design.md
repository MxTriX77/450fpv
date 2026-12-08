# Design: w26-air-and-battery

The scope prompt's B2 (temperature and altitude), B3 (battery) and B5 (rain on the props). Base: `unity/physics/physics-integration-2--w26-close` at model 112.

**How this was made.** Reading the code and the inventory (`docs/reviews/loose-ends/part-a.md`: LA-001, LA-004, LA-020, LA-069, LA-073, LA-117), web research, and hand arithmetic. Nothing was built or run. Every number below carries one of the labels **pilot / measured / published / derived / assumed**. A number marked *hand* is hand arithmetic to three digits; each task's hand-calculation script fixes the digits before a test asserts them (TST-06). A source marked *read* was opened in this session and is cited by its table, figure or page; one marked *to read* is named and its value is not used until an implementer has read it. Model, log-format, header-tag and decision numbers are `TBD` (D-072).

Contents: 1 the air (B2) · 2 the pack (B3) · 3 rain on the props (B5) · 4 determinism, randomness, cost · 5 proposed decisions · 6 what has no data · 7 files and overlaps.

---

## 1. The air (B2)

### 1.1 Where the air is fixed today

| # | Where | What is fixed | Reaches | Verdict |
|---|---|---|---|---|
| 1 | `assets-src/drone/drone.json:557` (`aero.air_density_kg_m3` 1.225, published ISA) → `Flight/Aero.cs:7, 86, 90, 104` | density | body and coil drag, the hull's moment | scaled |
| 2 | `Flight/VortexRing.cs:69`, `GroundEffect.cs:67`, `RotorWake.cs:55` (each 1.225, filled from row 1 by `DroneSpec.cs:694–700`) → `Flight/Propulsion.cs:376–378` (`_twoRhoArea`) | density | v_h of the ring, the ground and ceiling effect, the re-ingested wash, the own wake | scaled |
| 3 | `Flight/RotorFlapping.cs:77` → `:208` (the flap's air moment), `:234` (v_h) | density | hub moments, the edgewise flow's inflow | scaled |
| 4 | `Flight/RotorInterference.cs:61` → `:109`, `:124` | density | the rotors in each other's wake | scaled |
| 5 | `Contact/LegDamage.cs:129` (filled at `DroneSpec.cs:936, 969`) → `Contact/LoosePieces.cs:383` | density | a dropped leg's drag | scaled |
| 6 | `Flight/Propulsion.cs:317–320` (`_kT`, `_kQ`, `_hPerSpeed`), flown at `:703`, `:1349–1350`, `:1397`, `:1400` | **nothing: the tables carry no density** | thrust, torque, H-force | scaled (the gap the scope names) |
| 7 | `assets-src/tether.json:37` (`fiber.air_density_kg_m3` 1.225) → `Tether/FiberLine.cs:39` (drag at `:63, :73–74, :1399, :1988`), `Tether/RotorAir.cs:144, 280`, `Contact/PropStems.cs:275`, `Contact/PartStems.cs:620` | density | the line's drag and lift, the wash at the line and at the stems | scaled |
| 8 | `assets-src/tether.json:33` (`fiber.air_kinematic_viscosity_m2_s` 1.461e-5) → `Tether/FiberLine.cs:41, 56` | viscosity | the line's Reynolds number | scaled |
| 9 | `Contact/ContactSpec.cs:469` (`AirTemperature` 15), `:478` (conductivity 0.0253, kinematic viscosity 1.48e-5, Prandtl 0.71) → `Contact/MotorHealth.cs:123, 146, 226, 336–358` | temperature, viscosity, conductivity | the motors' start temperature, convection, radiation; and the two zeros of the copper's and the magnets' laws | scaled, and the two zeros fixed (1.4) |
| 10 | `Wind/Rain.cs:80, 150` (Atlas et al.'s fall speed, a sea-level fit) | density | the drops' fall speed, so the water content | scaled |
| 11 | `Wind/LensWater.cs:142, 145, 172, 186, 193, 376` (water's γ and μ at 15 °C; air's ν 1.5e-5; mean free path at 1 atm; 15 °C; vapour diffusivity at 15 °C; the literal 1.225 fallback) | all | the lens's water, drawn only | scaled (task 1.7) |
| 12 | `Wind/PlantWash.cs:40` (ν 1.5e-5), `:220` (1.225), `:525` (row 7); `App/Plants/FarmlandPlants.cs:102`; `Editor/Stills/PieceFields.cs:173` | density, viscosity | the plants' debris, drawn only | scaled (task 1.7) |

Three values of one viscosity are in the tree (1.461e-5, 1.48e-5, 1.5e-5 m²/s, each published "at 15–20 °C"). They stay as they are: each is multiplied by the same ratio, which keeps the reference flight's bits. Making them one number moves goldens and is left to a change that re-records them anyway (a note for the inventory).

### 1.2 The air's state

Inputs, in the setup and the header: air temperature t (°C), field elevation h (m), relative humidity φ (0–1).

| Quantity | Law | Constants | Label and source |
|---|---|---|---|
| Reference air | t₀ = 15 °C, p₀ = 101 325 Pa, dry, ρ₀ = 1.225 kg/m³ | | published: ISO 2533 / ICAO standard atmosphere at sea level (the page *to read*; `drone.json`'s aero note already flies it and says APC's tables are at it) |
| Absolute temperature | T = t + 273.15, T₀ = 15 + 273.15 | | published |
| Pressure at the field | π = p/p₀ = (1 − Γh/T₀)ⁿ | Γ = 0.0065 K/m, n = 5.25588 | published: the standard atmosphere's troposphere (n = g₀M/(R*Γ)); *to read* for the page |
| Vapour pressure | e = φ·e_s(t), e_s = 611.2·exp(17.67·t/(t + 243.5)) Pa | | published: Bolton 1980, the law `LensWater.Saturation` already flies |
| Density ratio | σ = ρ/ρ₀ = π·(T₀/T)·(1 − (1 − ε)·e/p) | ε = 0.62198 (water's molar mass over dry air's) | derived: the ideal-gas law for dry air and vapour, written about the reference, so R_d = p₀/(ρ₀T₀) = 287.053 J/(kg·K) (published 287.05287) |
| Viscosity ratio | m = μ/μ₀ = (T/T₀)^(3/2)·(T₀ + S)/(T + S) | S = 110.4 K | published: Sutherland's law with the U.S. Standard Atmosphere 1976's constant (β 1.458e-6, S 110.4 K, *read* in two secondary sources; the report's equation number *to read*) |
| Kinematic ratio | n_ν = ν/ν₀ = m/σ | | derived |
| Conductivity ratio | k/k₀ = m | | derived: constant Prandtl number; its own change over −15 to +30 °C is 0.72 to 0.707 (assumed from the tables `ContactSpec` cites), 0.6 % of a Nusselt law, written off in `D-TBD-b` |
| Density | ρ = ρ₀·σ | | derived; each consumer multiplies **its own** reference value by σ |

The setup's elevation is the field's. The air is the field's at every height the drone flies (assumed: up to 120 m above it the density falls 1.1 %, *hand*; written off in `D-TBD-b`).

Values (*hand*):

| Air | σ | σ^(−½) | m | n_ν |
|---|---|---|---|---|
| Frost: −15 °C, φ 0.8, 0 m | 1.1156 | 0.9468 | 0.9170 | 0.822 |
| Cold: 0 °C, φ 0.8, 0 m | 1.0530 | 0.9745 | 0.9590 | 0.911 |
| Mild: 15 °C, dry, 0 m (the reference) | 1 | 1 | 1 | 1 |
| Hot: 30 °C, φ 0.5, 0 m | 0.9430 | 1.0298 | 1.0399 | 1.103 |
| Mild at 500 / 1000 / 1500 / 2000 m | 0.9421 / 0.8870 / 0.8345 / 0.7846 | 1.0303 / 1.0618 / 1.0947 / 1.1290 | 1 | 1.061 / 1.127 / 1.198 / 1.275 |
| Hot at 1500 m | 0.7869 | 1.1273 | 1.0399 | 1.322 |

Humidity's share of σ: 0.06 % in Frost, 0.18 % in Cold, 0.79 % in Hot (derived).

### 1.3 The reference flight keeps its bits

**The rule.** Every air-dependent quantity is its reference value **times a ratio that is exactly 1.0 at the reference air, or plus a difference that is exactly 0.0**. No consumer recomputes an absolute property from the gas law.

Why that is bit-identical and not merely close, under IEEE 754 round-to-nearest:
- t = 15 and T₀ are made by the same expression, so T₀/T = x/x = 1.
- h = 0: 1 − Γ·0/T₀ = 1; `DetMath.Log(1)` is exactly 0 (its m = 1, e = 0, s = 0) and `DetMath.Exp(0)` exactly 1 (its k = 0, r = 0), so π = Exp(n·Log(1)) = 1.
- φ = 0: e = 0·e_s = 0, e/p = 0, 1 − 0.37802·0 = 1.
- So σ = 1·1·1 = 1; m = 1·√1·(x/x) = 1; n_ν = 1/1 = 1; σ^(−0.4) = Exp(−0.4·0) = 1; t − 15 = 0.
- x·1 = x, x + 0 = x and x − 0 = x for every finite x.

**Two reference flights.** A `FlightSetup` whose `Air` is null is untouched: nothing is multiplied (benches, the goldens, the kept audits, a log without the air's entry). A setup whose `Air` is the reference (the app's Mild at 0 m) is multiplied by exact ones. The two give the same bits, which a test asserts on the powered golden's states, and `SessionTests.TheFlightFliesTheGoldensEffects` keeps holding in the app.

**The header.** The air's entry is written only when `Air` is set, so a golden's header keeps its bytes too.

### 1.4 The air's reach

`FlightCore` makes the air's state once, from `FlightSetup.Air`, and applies it to **its own copies** of the specs before it builds anything. The setup's objects are never changed, so the header records the specs as the file has them (their densities are the reference's) and the air's entry beside them; a replay re-derives the same bits through `DetMath`.

| Consumer | What changes | Where |
|---|---|---|
| Rotor thrust and torque | `_kT`, `_kQ` × σ: the table's C_T(rpm, J) and C_P(rpm, J) held, T = C_T·ρn²D⁴ | `Propulsion`'s constructor takes σ (1 by default) |
| H-force | `_hPerSpeed` × σ (its derivation is ½ρ × blade integrals, `drone.json:448`) | the same |
| C_T for the ring's and the wake's slopes (`Propulsion.cs:383`) | unchanged: (k_T σ)/(ρ₀σ); computed from the unscaled pair | the same |
| v_h everywhere | each spec's `AirDensity` × σ on the core's copy | `FlightCore`'s constructor |
| Flapping | the same field: the air's flap moment and Lock number scale with σ | the same |
| Body, coil, hull | `AeroSpec.AirDensity` × σ | the same |
| Loose pieces | `LegDamageSpec.AirDensity` × σ on a clone of the contact spec | the same |
| The line, the wash at the line, the stems in the wash | a derived `TetherTable` whose two air rows are the file's × σ and × n_ν; every reader gets that table (`FiberLine`, `RotorAir`, `PropStems`, `PartStems`) | `TetherTable.WithAir`, passed by `FlightCore` |
| The drops | `RainField.FallSpeed` × σ^(−0.4) (published: Foote and du Toit 1969, the density correction of Gunn and Kinzer's sea-level speeds; the exponent *to read*), so the water content ρ_w R/V follows | `RainField`'s constructor takes σ |
| The motors' air | `ContactSpec.AirTemperature` = t; `AirViscosity` × n_ν; `AirConductivity` × m | the clone above |
| The motors' own cold | see below | `MotorHealth` |
| The packs | the air's temperature, ν and k for the pack's convection and its start (section 2.5) | `Battery` |
| The gyro's temperature (the scope's B4, another change) | `FlightCore.Air` is public for it | — |

**The motors' two zeros.** `MotorHealth` measures the copper's resistance rise and the magnets' flux loss **from the air's temperature**: `_rwa` is the winding at the air's temperature (`MotorHealth.cs:123`) and the Kt factor is 1 + α_B·(T_s − T_air) (`:277`). So a motor that starts at −15 °C is today the same motor as one that starts at +15 °C. The file's resistance (0.11 Ω, a bench fit) and Kv (900) are numbers at one temperature, taken as the reference's 15 °C (assumed: the makers' benches are at room temperature, 5–10 K above, which is 0.6–1.2 % of Kt and inside the per-flight Kv draw's σ of 2 %). The change:
- the resistance handed to `Propulsion.SetWinding` is R_w(T_w) − R_w(15 °C), with R_w(15 °C) a new constant beside `_rwa` (which stays the heat equation's own linearisation point, R_w at the air's temperature);
- the Kt factor is 1 + α_B·((T_s − T_air) + (T_air − 15)).

Both are today's bits at 15 °C. In Frost a motor starts with its winding 11.8 % lower (0.046 Ω × 0.00393 /K × −30 K = −5.4 mΩ of the chain's 110) and its Kt 3.6 % higher (−0.0012 /K × −30 K), published coefficients both (`ContactSpec.cs:474`, `drone.json`'s `magnet_remanence_coefficient_per_k`). At a 3 kg hover that is +0.7 point of command against the density's −2.8 (*hand*); at full command the two cancel (36.63 N a rotor against 36.62).

**Rain needs liquid water.** A flight with rain and an air below 0 °C is refused at setup with a message; the app never builds one (1.6).

**The drawn air** (task 1.7; it never reaches the flight): `LensWater` and `PlantWash` take the same state. Density and viscosity by the ratios above; the lens's air temperature = t; its vapour diffusivity, water viscosity, surface tension and the air's mean free path by published laws normalised at 15 °C (each *to read*: Pruppacher and Klett's diffusivity ∝ T^1.94/p; Kestin et al. 1978 for water's viscosity; the IAPWS surface-tension equation; λ ∝ T/p). Water's viscosity is 1.52 mPa·s at 5 °C against 1.138 at 15 and 0.80 at 30 (published values, *to read* with the law), so a cold rain's drops run about a third slower on the glass; that is why the lens is in scope at all. The lens's humidity in rain stays its own 0.90.

### 1.5 What the air does not move (the numbers for `D-TBD-b`)

Threshold: 1 point of hover command or 1 % of a force, as the inventory's rows use.

| Left out | Size | Reason |
|---|---|---|
| The rotor tables' rpm axis read at an equal Reynolds number (rpm·ν₀/ν) | at the 1 kg hover C_T +0.8 % in Frost, −0.3 % in Hot; under 0.2 point of command (*hand*, from `static_thrust_ratio`: 1.0037 at 10 000 and 1.0083 at 11 000 rpm) | the scope: "the table's coefficients held". APC's trend with rpm is Reynolds and Mach together and cannot be split from the file, so the correction's size is itself uncertain between a quarter of that and all of it |
| The body's drag coefficient with Reynolds number | Re moves +22 % to −24 % about 10⁵ | subcritical bluff bodies; LA-008 owns the coefficient |
| Prandtl number | 0.6 % of a Nusselt law | section 1.2 |
| The air above the field | −1.1 % of ρ at 120 m | section 1.2 |
| Rain raising the humidity in the density | −0.57 % of ρ at 15 °C from φ 0 to 0.9; −0.63 % at 30 °C from 0.5 to 0.9 (0.15 point) | so a rain flight at the reference air keeps its bits |
| Compressibility | tip Mach 0.35 at the hover; no law in the model uses it | no change |
| The wind's speeds and spectra | none | the levels are the pilot's categories (K§8.6); density and viscosity do not enter the turbulence's published σ's and scales. Thermal stability by season is not modelled (section 6) |
| Gravity with elevation | −0.05 % at 1500 m | |

### 1.6 The setup: what it shows

Two new rows after Rain (and a third only in the cold), in the screen's existing controls. PRD-04 and APP-03 change with `D-TBD-a`.

| Row | Control | Shows | Default |
|---|---|---|---|
| **Air** | four segments, as Wind and Rain have them | "Frost −15 °C", "Cold 0 °C", "Mild 15 °C", "Hot 30 °C". Under it, one line in small type, only when the density differs from the reference by 0.5 % or more: "Air N % denser than at 15 °C, sea level" or "… thinner …", N the whole per cent of \|σ − 1\| | Mild |
| **Elevation** | −, a slider, +, and the value, as Payload has them | "0 m" to "2000 m" in 100 m steps | 0 m |
| **Packs** (shown only with Frost or Cold) | two segments | "Kept warm", "Cold-soaked" | Kept warm |

- **Frost has no rain:** with Frost chosen the Rain row offers Sunny only, the other two are not selectable, and the Air row's small line is followed by "No rain in frost". Choosing Frost sets the rain to Sunny.
- **No places.** The presets are seasons of a temperate inland climate, named by their feel (assumed categories spanning the scope's −15 to +30 °C).
- **What each maps to:** `FlightSetup.Air` = {t, h, φ} with φ 0.8, 0.8, 0 and 0.5 (assumed: winter air is near 80–90 %, a summer afternoon near 50 %; the reference is the standard's dry air; section 1.2 gives what φ is worth). `FlightSetup.StartPackTemperature` = 20 °C with "Kept warm" in Frost or Cold (assumed: a pocket or a warmed box; the one number here that is the pilot's practice, section 6), else the air's.
- **Saved:** `setup.json` gains `air` (the preset's name), `elevation_m` and `packs_warm`. A file without them loads with the defaults and no error.
- **Not shown:** pressure, humidity, the density as a number, the pack's temperature. The log's header has them all.

### 1.7 The computed moves

The drone at take-off with a full spool: 4.958 kg with 1 kg of cargo, 6.958 kg with 3 kg (derived, `drone.json`). Per rotor, in a steady hover:

- T = W/4 = k_T σ f_T(rpm) ω², so ω ∝ σ^(−½), less up to 0.2 % by the table's own trend f_T(rpm);
- Q = κ T f_Q/f_T, so the torque and the motor's current i = (Q + K_t I₀)/K_t **do not move** with the air but for the tables' own trend with rpm, up to 0.5 %;
- the motor's voltage V_m = K_e ω + i R_m, so only its back-EMF part moves;
- the command is d = V_m/V_bus with V_bus = n_s·OCV − R_pack·4 d i (model 112's pack: R_pack = 18 mΩ, a full pack 25.2 V); the mixer throttle is (d − 0.055)/0.945 (`dshot_idle_value` 550, published in `FcSettings`).

At full command the rotor speed is the positive root of c ω² + (K_t K_e/R_eff) ω − (K_t U/R_eff − K_t I₀) = 0, with c = κ k_T f_Q σ and R_eff = R_m + 4 R_pack (derived: the DC motor of `Propulsion.cs:57–59` on the pack's line).

Reference values (*hand*; K_e = K_t = 0.010610, R_m 0.11 Ω, I₀ 1.4 A, k_T 1.40e-5, κ 0.0144, all from `drone.json`): 1 kg: 8900 rpm, 17.91 A a motor, V_m 11.858 V, command 48.2 %, **mixer 45.2 %** (`LiftoffTests` measured 45.5 % headless, `fc-profiles.md`: the hand method holds to 0.3 point); 3 kg: 10 509 rpm, 24.35 A, V_m 14.355 V, command 59.4 %, **mixer 57.1 %** (PHB-03's "50–65 % motor power" for a loaded drone). Full command on a full pack: 14 840 rpm, 34.83 N a rotor, 47.7 A (the file's note says 47.7 A and 14.17 kgf).

Moves by the air's density alone (motors and pack at the reference; *hand*; the hover speed with the table's f_T, the mixer's points without it, good to 0.1 point):

| Air | Hover rpm × | Mixer, 1 kg (points) | Mixer, 3 kg (points) | Thrust at full command × | Thrust-to-weight at 3 kg | Punch margin at 3 kg (g) |
|---|---|---|---|---|---|---|
| Frost | 0.948 | −2.3 | −2.8 | 1.051 | 2.15 | 1.15 |
| Cold | 0.975 | −1.1 | −1.4 | 1.024 | 2.09 | 1.09 |
| Mild (reference) | 1 | 0 (45.2 %) | 0 (57.1 %) | 1 (34.83 N) | 2.04 | 1.04 |
| Hot | 1.029 | +1.3 | +1.6 | 0.973 | 1.99 | 0.99 |
| Mild at 500 m | 1.030 | +1.3 | +1.6 | 0.972 | 1.99 | 0.99 |
| Mild at 1000 m | 1.061 | +2.7 | +3.3 | 0.945 | 1.93 | 0.93 |
| Mild at 1500 m | 1.093 | +4.1 | +5.1 | 0.916 | 1.87 | 0.87 |
| Hot at 1500 m | 1.125 | +5.6 | +6.8 | 0.889 | 1.82 | 0.82 |

Three things a test can check and a known-wrong cannot fake:
- **Hover speed follows σ^(−½) and the hover current does not move.** Today's model fails it: with the six fields changed and the tables untouched the hover speed stays put (the known-wrong of spec scenario "The unscaled tables fail").
- **Full command gains less than the density.** +11.6 % of density gives +5.1 % of thrust in Frost, because the denser air loads the motor and its speed falls 2.8 %. A model that scales full thrust by σ fails it.
- **The ring forms at a faster descent in thin air:** v_h × σ^(−½), so +9.5 % at 1500 m and −5.3 % in Frost, read from the `VortexRingEntered` event's own v_h.

The pack's and the motors' temperatures move the same numbers again (sections 1.4 and 2.7). The hover's speed and current do not depend on the pack at all; the command's moves and the full-command row above are on model 112's pack, the one flying when this lands. The tests assert the hand-calculation script's numbers for the supply they fly: the hover on the pack as it is, full command on a stiff bench supply, so that the pack's change (task 1.2) moves neither test's meaning.

### 1.8 The log

- **Header:** a new entry (tag `TBD`), written when `FlightSetup.Air` is set: t, h, φ, then for a reader p, σ, m and ρ at the aero block's reference. `LogHeader.SetupFieldsLogged` gains `Air`. A log without the entry flew its specs' own air; it still replays bit for bit.
- **Reader:** `FlightLogReader` prints one line: "air: −15 °C, 0 m, humidity 0.80: 101 325 Pa, 1.367 kg/m³ (× 1.1156), viscosity × 0.917".
- **Record:** unchanged. **Format:** unchanged (an unknown header entry is skipped by an old reader). **Model:** `TBD`; no golden moves.

---

## 2. The pack (B3)

### 2.1 Today

`Propulsion.cs:1051–1054, 1172–1174`: each pack is n_s·OCV(SoC) behind n_s·R_cell/n_p, two in parallel, the bus solved in closed form with the ESCs' load. R_cell 12 mΩ is assumed, the OCV table is "read by shape" (`drone.json:474–475`), and nothing depends on time or temperature. `BatteryTests` (3) prove that model against itself.

### 2.2 Sources

| | Source | What was read, and where in it | Used for |
|---|---|---|---|
| S1 | Molicel INR-21700-P50B product data sheet, version 1.1 (one page) | the "Cell characteristics" table: 5000 mAh typical (18.0 Wh), 4850 minimum, 3.6 V, charge 4.2 V, cut-off 2.5 V, 60 A continuous with an 80 °C cut-off, discharge −40 to 60 °C, **AC impedance 6.5 mΩ at 30 % SoC, DC 12.8 mΩ at 50 % SoC**, 71 g maximum. Its four charts could not be rendered in this session | the cell's magnitudes |
| S2 | A reseller's tracing of S1's charts "Discharge Rate Characteristics" and "Discharge Temperature Characteristics" (stated reading error ±20 mAh, ±0.01 V) | the two tables below, whole | identification and validation; **re-digitised from S1 itself in task 1.3 before any number is asserted** |
| S3 | Houmadi, Iamrod, Fernando, Kendrick, "Characterisation of a High Power 21700 Silicon-Graphite Cell…", MATSUS Spring 2026, abstract 268 | the abstract: the P50B has an NCA positive and a graphite–silicon-carbon negative; pulse tests at 25, 15, 5 and −5 °C; at −5 °C "the HPPC resistance increases substantially, ~ 98 % higher compared to 25 °C"; 95 % of capacity at C/3 at −5 °C | a held-out cold check |
| S4 | Flaherty, "Cell proves its worth for eVTOLs", E-Mobility Engineering | the P45B (the P50B's forerunner) measured by About:Energy: DC resistance 13.8 mΩ, "7.86 mΩ for 0.2 seconds" | the share of the DC resistance that is there within 0.2 s |
| S5 | Zatta et al., "Holistic Testing and Characterization of Commercial 18650 Lithium-Ion Cells", Batteries 10(7), 248 (2024) | Table 1 (P30B: 3000 mAh, 17 mΩ, 47 g); Table 3 (thermal capacity 70.2 J/K); Appendix A, Tables A1 and A3, rows at 25 °C: P30B at SoC 0.5: R_s 11.6 mΩ, R₁ 10.8 mΩ, C₁ 1862 F, R₂ 9.0 mΩ, C₂ 19 562 F; P28A at SoC 0.1 / 0.5 / 0.9: R_s 19.1 / 17.3 / 18.4, R₁ 12.8 / 7.7 / 10.6, R₂ 10.1 / 6.3 / 5.6 mΩ. Tables at 5 and 40 °C and Figure 8 (dU/dT of the P30B) *to read* | the slow time constants, the shape against SoC |
| S6 | Khan et al., "High-power lithium-ion battery characterization dataset…", Scientific Data 12, 1506 (2025), data at OSF 10.17605/OSF.IO/9CEAV | the description: Molicel P42A (21700, 4.2 A·h), 12 s pulses at C/2 to 8C at 5, 25 and 40 °C (its Figure 7: "resistance falls as C-rate rises", 5 °C higher throughout). The series themselves *to read* | the fast time constant from real pulse shapes; the pre-registered check of 2.10 |
| S7 | Battery Mooch's bench of the P50B (a forum post) | by a search summary only: DC resistance 9.30–9.52 mΩ on two batches, 8.2 mΩ on another; his method *to read* | printed beside the model, not asserted |
| S8 | Serik, Adair, Bakenov, Uzakbaiuly, "Entropy profile of NCR 18650 cylindrical cell…", Heliyon 10(18), e37654 (2024) | Table 3, ΔS by the potentiometric method at SoC 90 … 20 %: 9.60, 10.50, 5.10, 6.76, 19.42, 14.33, 6.76, −5.60 (units not printed; read as J/(mol·K)) | the entropic coefficient, provisional |
| S9 | Steinhardt et al., J. Energy Storage 42, 103065 (2021) | the abstract: a jelly roll's heat capacity rises 0.2 %/K and barely moves with SoC. Its values *to read* | the specific heat |

S2's tables (published, traced):

| Rate | Capacity (mAh) | End (V) | V at 1000 mAh | Energy (Wh) | Mean V |
|---|---|---|---|---|---|
| 0.2C | 4926 | 2.50 | 3.96 | 17.63 | 3.58 |
| 0.5C | 4834 | 2.50 | 3.92 | 17.23 | 3.56 |
| 1C | 4800 | 2.50 | 3.88 | 16.94 | 3.53 |
| 10 A | 4815 | 2.50 | 3.81 | 16.71 | 3.47 |
| 20 A | 4846 | 2.50 | 3.70 | 16.37 | 3.38 |
| 30 A | 4547 | 2.67 | 3.60 | 15.21 | 3.35 |
| 50 A | 2544 | 3.22 | 3.44 | 8.64 | 3.40 |
| 60 A | 2144 | 3.21 | 3.35 | 7.16 | 3.34 |

| Temperature | Capacity (mAh) | V at 1000 mAh | Mean V | Energy (Wh) |
|---|---|---|---|---|
| −40 °C | 4171 | 3.46 | 3.17 | 13.21 |
| 0 °C | 4523 | 3.80 | 3.48 | 15.74 |
| 10 °C | 4647 | 3.84 | 3.51 | 16.31 |
| 23 °C | 4817 | 3.88 | 3.50 | 16.87 |
| 45 °C | 4961 | 3.91 | 3.50 | 17.39 |
| 60 °C | 4978 | 3.92 | 3.52 | 17.53 |

The temperature chart prints no current; its 23 °C curve equals the rate chart's 1C curve at 1000 mAh to the volt's second place and in capacity to 17 mAh, so it is read as 1C, 5 A (derived). The −40 °C curve "falls to about 2.63 V in its first 50 mAh, then recovers to about 3.49 V near 613 mAh": a cold cell sagging hard and warming itself, on the maker's own sheet. The 30, 50 and 60 A curves end above 2.5 V; read as the 80 °C cut-off the sheet prints beside the 60 A rating (derived).

### 2.3 The circuit

Per cell, with i the cell's current (the pack's over n_p, positive in discharge), s its state of charge, T its temperature (K):

```
V      = U(s, T) − i·R0(s, T) − v1 − v2
dv_j/dt = (i·R_j(s, T) − v_j) / (R_j(s, T)·C_j)          j = 1, 2
ds/dt   = −i / Q
U(s, T)   = U0(s) + (T − T_r)·D(s)
R_j(s, T) = R_j°·g_j(s)·a(T)                              j = 0, 1, 2
a(T)      = f_e + f_i·exp(B_i·(1/T − 1/T_r)) + f_c·exp(B_c·(1/T − 1/T_r))
```

- R0 is everything faster than a sub-step can show and a pilot can feel: the ohmic part and the charge transfer, **the resistance at 0.2 s**. The data sheet's 1 kHz value is its floor.
- RC1 is the seconds: what makes a punch-out sag on after the first drop. RC2 is the minutes: what makes a held climb sag further and the hover's voltage settle low.
- a(T) is one factor for the three elements (assumed: the data cannot split them): an electronic share that does not move with temperature, the electrolyte's share with a low activation energy, and the charge transfer's with a high one. The capacitances do not move with temperature (assumed), so each time constant grows with its resistance, as a diffusion time does.
- D(s) = dU/dT is the entropic coefficient. It enters twice, as thermodynamics requires: the open-circuit voltage's own drift with temperature and the reversible heat (2.5).

### 2.4 The numbers

Provisional, so that the core can be written and tested now; task 1.3 replaces each from the digitised sheet and the pulse series, by the procedure below. T_r = 23 °C, the sheet's.

| Parameter | Provisional value | Label | From |
|---|---|---|---|
| Q | 5.0 A·h | published | S1 (typical) |
| U0(s), 21 points | today's table, checked at one point: 3.98 V at s 0.8 against S2's 0.2C curve + 1 A × 20 mΩ = 3.98 | assumed until 1.3 digitises the 0.2C curve and adds 1 A × (R0 + R1 + R2) | S1's rate chart |
| R0° | 7.3 mΩ | derived | S1's DC 12.8 mΩ × S4's 7.86/13.8; above S1's AC 6.5 |
| R1°, C1 | 5.5 mΩ, 727 F (τ₁ 4 s) | derived, its pulse length assumed | so that the 10 s resistance is S1's 12.8 mΩ (12.9 by this set); its 2 s resistance is then 9.6 mΩ, where S7's 9.3–9.5 sit |
| R2°, C2 | 7.2 mΩ, 16 700 F (τ₂ 120 s) | derived | so that the long-pulse total is 20 mΩ: S2's rate chart at 1000 mAh falls 0.15 V from 1 A to 10 A (17 ± 3 mΩ with some self-heating); S5's P30B, scaled by capacity, totals 18.9 mΩ with pairs at 20 s and 176 s |
| g_j(s) | at s 0.1 / 0.5 / 0.9: R0 × 1.10 / 1 / 1.06; R1 × 1.66 / 1 / 1.38; R2 × 1.60 / 1 / 0.89 | published ratios of another cell, assumed for this one | S5 Table A1 (P28A) |
| a(T) | f_e 0.33, f_i 0.64, B_i 2000 K, f_c 0.03, B_c 7500 K | derived | fitted to S2's temperature chart (table below). The two activation energies, 17 and 62 kJ/mol, are inside the ranges published for carbonate electrolytes' conductivity and for charge transfer (*to read*: Jow et al., J. Electrochem. Soc. 165, 2018) |
| D(s) | at s 0.9 … 0.2: +0.10, +0.11, +0.05, +0.07, +0.20, +0.15, +0.07, −0.06 mV/K | published for an NCA 18650, assumed for this cell | S8 Table 3 over Faraday's constant |
| Cell mass | 0.0705 kg | published | `drone.json`'s pack note |
| Specific heat | 1000 J/(kg·K) | assumed inside 950–1100 | S9 *to read*; S2's own 50 and 60 A curves, ended at 80 °C, give about 1100 by an energy balance (derived, *hand*) |

a(T) by this set, against what S2's temperature chart gives when its fall at 1000 mAh is read as 5 A through the long-pulse resistance (OCV 3.98 V there):

| °C | −40 | −15 | −5 | 0 | 10 | 15 | 20 | 23 | 30 | 45 | 60 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| a(T), the set | 32 | 3.31 | 2.05 | 1.71 | 1.30 | 1.16 | 1.05 | 1 | 0.89 | 0.74 | 0.63 |
| S2, isothermal reading | 23–32 (the first 50 mAh) | | | 1.8 | 1.4 | | | 1 | | 0.7 | 0.6 |
| S3 | | | 1.98 × the 25 °C value (the set: 2.12) | | | | | | | | |

**By hand, the provisional set against S2's rate chart** (a check of the structure, not the validation): V at 1000 mAh with the cell's own heating in still air comes to 3.81 V at 10 A (S2: 3.81), 3.67 at 20 A (3.70), 3.59 at 30 A (3.60), 3.30 at 60 A (3.35); at 60 A the set reaches 80 °C after about 1800–1900 mAh against the sheet's 2144. At 5 A it gives 3.83, 3.86, 3.91 and 3.92 V at 0, 10, 45 and 60 °C (S2: 3.80, 3.84, 3.91, 3.92); at −40 °C a first dip to about 2.8–3.0 V (S2: 2.63) and about 3.65–3.75 V at 613 mAh (S2: 3.49). So by hand the set is a little too conductive between −40 and −20 °C, or warms the cold cell too fast: the band Frost carries, below.

**Identification, then validation, with the two sets declared now** (the guardrail: fitting is not validating):

| | Data | Fixes |
|---|---|---|
| Identification | S1's two impedance rows; S2's 0.2C curve; S2's temperature chart at 0, 10, 23, 45 and 60 °C, and its −40 °C curve's first dip (the law's cold end: above 0 °C the charge transfer's share is too small to fix); S6's pulse series at 25 °C (the fast pair's time constant and the split between R0 and R1, scaled to S1's magnitudes); S5's tables (the slow pair, g_j) | U0, R0°, R1°, C1, R2°, C2, g_j, a(T) |
| Validation, held out | S2's rate chart from 0.5C to 60 A (V at 1000 mAh, capacity, energy, and where the 50 and 60 A curves end); S2's −40 °C curve after its dip (the recovery and the capacity: the circuit and the temperature together); S3's ratio at −5 °C; S6's series at 5 and 40 °C | nothing: if a row fails, the model or an input is wrong and is found; no identified number is moved to pass it |

The provisional a(T) above was shaped by hand on the chart's five warm points, S3's ratio and the cold dip together; task 1.3 redoes it on the identification set alone, so that S3's ratio is a true check.

**Frost sits between the sheet's curves.** The pilot's −15 °C is an interpolation between the sheet's 0 °C and −40 °C curves: 3.3 × the 23 °C resistance by the provisional set. The cold curve's own recovery (3.49 V at 613 mAh, a cell warmed to about −20 °C by then) allows 3–4.5. That band is the cold-soaked column of 2.7.

Tolerances of the validation (the tracing error is ±0.01 V and ±20 mAh; the sheet prints no cooling, so the bench flies still air at 10 W/(m²·K), assumed, and prints its sensitivity to 5 and 20):
- V at 1000 mAh within 0.04 V from 0.5C to 30 A and within 0.08 V at 50 and 60 A;
- capacity and energy within 3 % from 0.5C to 20 A;
- the charge delivered when the cell reaches 80 °C at 50 and 60 A within 20 % of 2544 and 2144 mAh;
- at −40 °C and 5 A, at least 3.3 V at 613 mAh and no more than 3.7 V (the sheet: 3.49 V), and 4171 mAh to the cut-off within 6 %;
- the 10 s resistance at −5 °C over that at 25 °C within 15 % of 1.98.

And of the identification's own rows, which the tests also hold: the 10 s resistance at 23 °C and half charge within 10 % of 12.8 mΩ, the first sub-step's between 6.5 and 8.2 mΩ, and at −40 °C and 5 A the lowest voltage in the first 100 mAh within 0.25 V of 2.63 V.

### 2.5 The pack's temperature

One temperature a pack (its twelve cells' mean), a state like the charge.

```
C·dT/dt = n·q − G·(T − T_air)
q       = i²·R0 + v1²/R1 + v2²/R2 − i·T·D(s)              per cell
C       = n·m_cell·c_p
G       = 1 / ( R_w''/A + 1/(A·(h_c + h_r)) )
h_c     = ( (s_w·h(u_w) + (1 − s_w)·h(u))³ + h_n³ )^(1/3)
```

- **Heat in.** The losses are the resistors' (i²R0 and each pair's v²/R, not i·v: the rest of i·v is stored in the pair and comes back), plus the reversible heat −i·T·D. With S8's table the reversible heat is **cooling** over most of a discharge: at a 3 kg hover (15 A a cell) −0.4 W a cell against 3.6 W of loss, and heating below 25 % of charge (derived, *hand*).
- **Heat out.** Forced convection on the pack's box (0.047 × 0.045 × 0.22 m, A = 0.0447 m², `drone.json`) by Churchill and Bernstein's cylinder in crossflow on its 0.046 m width, the law `MotorHealth` already flies and cites, at two airspeeds: the drone's (u, the hubs' mean speed through the air, the wind included) and the rotors' wash on the share s_w of the pack that lies under the discs (u_w² = u² + (1.5 v_h)², v_h the rotors' mean; 1.5 is the actuator disc's 1 + z/√(z² + R²) at the pack's 0.078 m below the disc plane, published law, derived value). s_w = 0.4 (derived by hand from the plan: the pack's ends lie within R of the hubs, its middle does not; task 1.2 computes it from the file). Natural convection h_n by Churchill and Chu and the blend by the cube, both as `MotorHealth` has them; radiation h_r = εσ(T² + T_a²)(T + T_a) with ε 0.9 (assumed: shrink wrap).
- **The wrap.** R_w'' = 0.01 m²·K/W (assumed, band 0–0.04): the shrink wrap touches each cell along a strip and bridges air pockets between them. **This is the model's largest unknown** (section 6). G comes to about 1.3 W/K a pack in a still hover and 2.2 in a 20 m/s cruise, 0.7–4.2 over the band (*hand*; h = 73 W/(m²·K) at 15 m/s, 88 at 20, 38 at 5), so the pack's time constant C/G is 6–11 minutes.
- **The share out of the wash** sees the drone's airspeed alone, so natural convection in a still hover. The air the rotors draw in around the frame is left out (assumed), which errs warm.
- **The cell's inside** is lumped with its skin: a cylinder with uniform heating has its mean r/(4k) above its surface, 2.7e-3 m²·K/W at a radial conductivity of 1 W/(m·K) (assumed inside the published 0.2–1.5, *to read* in S9), a quarter of the wrap's assumed value and inside its band.
- **The start.** `FlightSetup.StartPackTemperature`; unset, the air's.
- **Steady rises in a still hover** (*hand*, G 1.3 W/K, the resistance falling as the pack warms): +12 K at 1 kg (15 W a pack) and +28 K at 3 kg (35 W), 20–40 K over the wrap's band. So in Hot a 3 kg hover's pack settles near 55–60 °C, at the sheet's 60 °C ambient limit and under its 80 °C cut-off.

### 2.6 In the step

- **Once a step** (1 kHz): each pack's R0, R1, R2 and its two time constants from its s and T (five table reads and two exponentials a pack), and its open-circuit voltage's drift. s moves under 3e-6 a step at 50 A a cell and T under 1e-3 K, so coefficients held for a step are exact to 1e-5.
- **Each sub-step** (4 kHz), unchanged in form: each pack is a source E_k = n_s·(U − v1 − v2) behind r_k = n_s·R0/n_p; the bus is `Propulsion.Bus`'s closed form with those two in parallel. Then each pair by backward Euler on its linear law, v ← v + (h/(τ + h))·(i·R − v) (unconditionally stable, the form the ESC's filter has), the charge as today, and the losses' sum.
- **Once a step, at its end:** the conductance from the step's airspeeds and the temperature by backward Euler, T ← (C·T + dt·(P + G·T_air))/(C + dt·G).
- **A pack without the cell block** (a bench's, `drone_skids.json`, the kept audits) flies model 112's line bit for bit: the new terms are behind one null check.
- **Charging** (a braking rotor's current) reads the same tables (assumed: braking pulses are milliseconds and a few amps).

### 2.7 What the pilot feels (hand numbers, the bench prints the real ones)

A full pack, 3 kg of cargo, the provisional set. Pack-level resistance is 1.5 × the cell's (6 in series, 4 strings).

| | Mild, pack 15 °C | Frost, pack kept at 20 °C | Frost, pack cold-soaked at −15 °C |
|---|---|---|---|
| Cell R0 / R1 / R2 (mΩ) | 8.5 / 6.4 / 8.4 | 7.7 / 5.8 / 7.6 | 24.2 / 18.2 / 23.8 |
| τ₁ / τ₂ (s) | 4.6 / 139 | 4.2 / 127 | 13 / 397 |
| Hover mixer at liftoff | 58 % | 56 % | 61 % |
| Bus in the hover | 23.7 V | 23.9 V | 22.2 V |
| Full command, 0.2 s in: bus, thrust-to-weight | 21.9 V, 2.07 | 22.2 V, 2.23 | 18.8 V, 1.67 |
| Full command, 3 s in | 21.3 V, 1.98 | about 21.6 V, 2.13 | about 18.1 V, 1.58 |
| 0.5 s after the punch, against the hover before it | 0.6 V lower | 0.6 V lower | 0.7 V lower |
| 5 s after | 0.25 V lower | 0.25 V lower | 0.7 V lower: it does not come back, the cold pack was still settling into its hover |

The punch is flown 60 s into the hover (10 s in the cold-soaked column, where the liftoff itself is the case). Over the cold band of 2.4 (3–4.5 × the 23 °C resistance) the cold-soaked punch starts at 17.4–19.1 V with a thrust-to-weight of 1.47–1.73.

- **A punch-out sags with a lag and recovers.** The first drop is R0's (as today's whole sag), then RC1 takes another 0.6 V over three seconds and the thrust falls about 4.5 % with it; released, the bus sits 0.6 V under its old hover level and comes back over ten seconds. Model 112's bus is flat through the punch and back at once.
- **Cold packs sag hard and warm in flight.** Cold-soaked, the liftoff takes 5 points more throttle than a warm pack's and a punch finds a thrust-to-weight of 1.67 instead of 2.23. Each cell then makes 8–11 W in the hover, 0.11–0.16 K/s: the pack passes 0 °C in about two minutes and +10 °C in about five, and the throttle comes back about 3 points. This is the sheet's −40 °C curve at a flight's scale.
- **Can it climb out at 3 kg?** On a full pack, yes in every preset: 0.6 g of margin at the worst (cold-soaked, mid-punch; 0.4 g at the cold band's end). The margin goes with the charge, as PHY-11 says: cold-soaked at 30 % charge the same punch gives 1.19 and 2.57 V a cell, the cut-off. In practice a pack at 30 % has been flying ten minutes and is warm; the bench prints both.
- **The controller and the OSD** read the bus voltage as today (`FlightController.Battery`, `FeedSignals.PackVolts`): no code changes there. In the pilot's profile sag compensation is 0 (LA-069), so a test flies it at 100 to show it follows the lagged sag through its 5 Hz filter. In a cold-soaked punch the bus sits at 3.0–3.1 V a cell, at the OSD's 3.0 V warning, which is what cold packs do.

### 2.8 The bench and the tests

- **`flightbench --cell`** flies the cell alone, with its temperature: every row of 2.4's validation list with the model's value, the published one, the difference, the tolerance and PASS or FAIL; S7's and S1's impedance rows printed beside the model's 0.2 s, 2 s and 10 s resistances; the still-air sensitivity.
- **`flightbench --battery`** flies the drone: a hover to the 3.0 V warning and to the cut-off at 1 and 3 kg in Mild, Frost kept warm, Frost cold-soaked and Hot (the punch in Hot at 1500 m too); for each the flight time, the liftoff throttle, the punch's bus voltage and thrust-to-weight at 0.2 s and 3 s and the bus 0.5 s and 5 s after, the pack's temperature at 0, 2, 5 and 10 minutes and at the end, and the pure-resistor pack beside each. "Cold against warm" is this table.
- **Known-wrongs** (TST-03), each a spec's value and unreachable from a pilot's flight:
  - *the pure resistor*: the same pack with R1 = R2 = 0 and R0 its own 10 s resistance. It must fail the sag-recovery test (no lag, no recovery).
  - *the isothermal pack*: the same pack with an infinite heat capacity. It must fail the cold test (the throttle never comes back) and the −40 °C curve's recovery.
- **Conservation**, a unit test on the cell: over any current history, ∫U·i dt = ∫V·i dt + the resistors' heat + the pairs' stored energy, to rounding.

### 2.9 Data and log

- **`drone.json`**: each pack gains a `cell` block, every value labelled with its note: `reference_temperature_c`, `soc`, `ocv_v`, `r0_ohm`, `r1_ohm`, `r2_ohm` (each on `soc`), `c1_f`, `c2_f`, `temperature_law` (the five numbers of a(T)), `entropy_v_per_k` (on `soc`), `cell_mass_kg`, `specific_heat_j_per_kg_k`, `surface_m2`, `wash_share`, `emissivity`, `wrap_resistance_m2_k_per_w`. `r_cell_ohm` and the pack's own `ocv_v` stay for a pack without the block.
- **`FlightSetup.StartPackTemperature`** (°C; unset: the air's), in the header's list.
- **State:** each pack's v1, v2 and temperature (6 doubles) in `FlightState` and the step record (48 bytes more; a new log format, `TBD`). **Header:** a new entry (tag `TBD`) with the cell blocks and the start temperature. **Reader:** the pack's temperature, its sag split into the ohmic and the lagged parts, in the dump and the crash report (LOG-03: "the pack had sagged" gets its cause).
- **Model** `TBD`: every powered golden moves; audited case by case (task 2.1).

### 2.10 The linear circuit's known limit, and the check agreed now

A resistor for the charge transfer is its small-signal value. At large currents its overpotential grows as the logarithm of the current (Butler–Volmer), so a linear element fitted at 1C overstates the sag at 10C, most in the cold where that share is largest. The provisional set shows the sign already: right at 10–30 A, 0.05 V low at 60 A, and S6 states that the pulse resistance falls with the rate. For the pilot it is the cold punch: the linear set's 18.8 V could really be nearer 19.5 V (*hand*, the charge-transfer share taken as Tafel-limited).

No published cold pulse above 2C was found for this class (section 6), so the change keeps the scope's linear form and agrees the test first: on S6's series at 5 °C, the model's 12 s resistance at 8C over that at C/2, each with the cell's own heating, must match the data's ratio within 10 %. If it does not, the charge-transfer share of R0 becomes η = (2RT/F)·asinh(i/(2 i₀(T))) with i₀ from the same series (one logarithm and one root a pack a step, linearised about the last sub-step's current so the bus's closed form stays), under a decision of its own. It is not built before that test fails.

---

## 3. Rain on the props (B5)

Calculated in the scope's order, stopping where a step comes out negligible. Thresholds, set before the numbers: a **mean** effect is flown if at its level's mean rate it moves the hover's current by 1 % or its command by 1 point; a **fluctuation** is flown if it reaches 10 % of a source already flown in the same band.

### 3.1 The rain the sim has

`Wind/Rain.cs`: Rain 2.5–10 mm/h, the Severe thunderstorm 10–50 mm/h, the rate drawn a flight; Marshall and Palmer's median drop and Atlas et al.'s fall speed (published, as the file cites). Derived, *hand*:

| Rate (mm/h) | Median drop D₀ (mm) | Fall speed (m/s) | Water content W (g/m³) | W over the air's density |
|---|---|---|---|---|
| 2.5 | 1.09 | 4.28 | 0.162 | 0.013 % |
| 6.25 (Rain's mean) | 1.32 | 4.97 | 0.349 | 0.028 % |
| 10 | 1.45 | 5.34 | 0.520 | 0.042 % |
| 30 (the storm's mean) | 1.83 | 6.21 | 1.34 | 0.11 % |
| 50 | 2.04 | 6.61 | 2.10 | 0.17 % |

### 3.2 The drops through a disc

A 1–2 mm drop answers the air in V/g ≈ 0.5 s, about 3 m of fall; the rotor's inflow is built over about one radius, 0.13 m. So the drops cross the disc at their own fall speed, not the air's (derived). What a blade meets is what it sweeps: the water in the volume its front sweeps a second, plus what falls on its planform.

- Struck mass a disc: ṁ_s = W·(N Ω F₁ + V_ax A_b)
- Torque, each struck drop leaving at its own radius with the blade's speed there (an inelastic strike): Q_r = W·N·Ω·(Ω F₃ + V_ax P₂)

with N = 2 blades, V_ax the drops' speed through the disc plane, and the blade's integrals from `drone.json`'s blade table (h_b = c·sin β + t·cos β, a section's height seen along its path): F₁ = ∫h_b r dr = 5.2e-5 m³, F₃ = ∫h_b r³ dr = 2.9e-7 m⁵, A_b = N∫c dr = 3.9e-3 m², P₂ = ∫c r² dr = 9.7e-6 m⁴ (derived, *hand* on five stations; the script redoes them on the table's forty).

**Is the strike inelastic, and does the water stay?** The sim's own published splash law (`LensWater.cs:310, 768`: Burzynski et al. 2020's ejected share of Riboux and Gordillo's parameter) reaches its cap, the whole drop ejected, at about 55 m/s for a 2 mm drop (*hand*; the law's measured range *to read*). The blade's outer half moves at 59–118 m/s in the hover and makes 82 % of Q_r: there a struck drop leaves as spray where it was struck. The inner half is slower and by the same law keeps about half of what strikes it; if all of that streams to the tip it adds 0.6 × Q_r (*hand*). So the estimate is **Q_r to 1.6 × Q_r**. The bound with every struck drop flung from the tip, 3.0 × Q_r, is contradicted by the splash law.

Hover at 1 kg (932 rad/s, 0.175 N·m and 17.9 A a rotor), *hand*:

| Rate (mm/h) | Struck (g/s a disc) | Q_r (mN·m) | Q_r over the rotor's torque | Motor current | With the inner half's deposit (× 1.6) |
|---|---|---|---|---|---|
| 2.5 | 0.019 | 0.093 | 0.05 % | +0.009 A | 0.09 % |
| 6.25 (Rain's mean) | 0.041 | 0.21 | 0.12 % | +0.019 A | 0.19 % |
| 10 | 0.061 | 0.31 | 0.18 % | +0.029 A | 0.28 % |
| 30 (the storm's mean) | 0.163 | 0.82 | **0.47 %** | +0.077 A | **0.75 %** |
| 50 | 0.259 | 1.30 | 0.74 % | +0.122 A | 1.2 % |

- At a 3 kg hover (1101 rad/s) 0.71 % at 50 mm/h. In a 20 m/s cruise (drops through the disc at 13.8 m/s) 1.45 × the hover's: 0.7–1.1 % at 30 mm/h and 1.1–1.7 % at 50.
- **Thrust.** The drops' own push on the blades is ṁ_s·V_fall = 1.7 mN at 50 mm/h, 0.014 % of a rotor's 12.2 N. At a fixed command the torque slows the rotor by 0.10 % (dω = −Q_r/(K_t K_e/R + 2Q/ω) = −0.93 rad/s) and the thrust by 0.20 %: 0.1 N in all, 10 g, against the 60 g of film the rain already puts on the airframe.
- **The command and the bus.** +0.05 point of command at 50 mm/h; the bus +0.24 A of 35.4 A (+0.15 A at 30 mm/h).

**Verdict (mean): written off, and it is the one close call here.** In the hover at the storm's mean rate 0.47–0.75 % of torque and of motor current and under 0.05 point of command; in Rain at most 0.28 %. Under the threshold at every level's mean rate. At the storm's top rate it is 0.7–1.2 % in the hover and up to 1.7 % in the cruise. Two reasons it is not flown all the same: no pilot can see a per cent of current in a storm's gusts, and no measurement exists to hold it against (section 6), which this scope asks of anything that flies.

### 3.3 Per-blade unevenness

Half the water is in drops above the median size, about 8 mg each at 50 mm/h (derived). A rotor is struck by about 16 of them a second: each gives the hub 0.64 mN·s in the disc's plane and slows the rotor by about 1 rad/s (0.1 %) for the motor's 40 ms.
- In the plane: a white shot force of 1.3e-5 N²/Hz, 0.036 N RMS up to 100 Hz, against the factory unbalance's 0.093 N line at the shaft rate (`MotorAsymmetry`'s G 6.3 at 932 rad/s, derived): a third of it in size, spread over kilohertz, and 0.011 N in any 10 Hz band the frame could ring in.
- Along the axis, through the motor's lag: 0.011 N RMS a rotor below 4 Hz, **5.6 %** of the own wake's 0.21 N (1.7 % of the thrust, `RotorWake.cs:40`). At the storm's mean rate 3.9 %.

**Verdict: written off**, under 10 % of the flown source in its band at the top rate.

### 3.4 Does a water film survive on the blade?

No. At 0.75 R the blade's surface is under Ω²r = 82 800 m/s², 8400 g (derived).
- **Nothing thick can hold.** A sessile drop is held by γ·a·(cos θ_r − cos θ_a) against its own ρ(2π/3)a³ Ω²r: with a hysteresis term of 0.5 (assumed for glass-filled nylon) nothing above a radius of about 15 µm stays.
- **What streams off is thin.** Even if every struck drop deposited, the film that carries that water to the tip is h = (3μ ṁ/(ρ²Ω²r c))^(1/3) = 6 µm at 50 mm/h (4 µm at 10, 2 µm at 2.5), moving at 0.8 m/s: 11 mg on a blade of 6.6 g, there for a tenth of a second (derived, a Nusselt film under the centrifugal load).
- **It is hydraulically smooth.** With the wall shear of a laminar plate at the section's Reynolds number of 9e4 (21 Pa), the film's roughness Reynolds number is about 3, an order under where roughness trips a boundary layer (derived; the limit *to read*).
- **The strikes themselves** are large against the boundary layer (millimetres against 0.2 mm) but rare: about 1.5 a blade a revolution at 50 mm/h, each disturbing about 4 mm of span for about 3 ms (assumed order), 2 % of the blade's span and time.

**Published heavy-rain airfoil data, and where the sim's rain sits against it.** NASA TP-3184 (Bezos, Dunham, Gentry, Melson 1992; abstract *read*): a NACA 64-210 with high-lift devices at liquid water contents of **16 to 46 g/m³**: "significant losses in maximum lift capability and increases in drag for a given lift" as the water content rose. Hansman and Craig (J. Aircraft 24(8), 559–566, 1987; abstract *read*): three airfoils at **1000 mm/h and a Reynolds number of 3.1e5**, the nearest to a blade section's 0.5–1e5: at low incidence the rain acts as a forced transition near the leading edge, and at high incidence two of the three did better wet, with less separation. The sim's heaviest rain is 2.1 g/m³: **8 to 22 times lighter** than the lightest of those tests. Scaled in proportion to the water content the lift loss is under 1 %, and its mechanism is the tripping that the strikes do on 2 % of the blade. No rain test of a small propeller with numbers was found (section 6).

**Verdict: written off.**

### 3.5 The current and the heat that follow

From 3.2, at 50 mm/h in the hover, by Q_r (up to 1.6 × each with the inner half's deposit): +0.12 A a motor (+0.7 %), the copper's loss +1.4 % (0.2 W of 14.7 W), the bus +0.24 A, the flight time −0.7 %. At the storm's mean rate about 0.6 of each. Beside them, not on the props: the rain cooling a 45 °C bell by a few watts lowers its winding 3–8 K and its resistance by about 1 % of the chain's; the rain on a warm pack's skin could at most double its conductance, 5 K and 13 mV a cell (*hand*, both bounds). **Written off** with the rest.

### 3.6 What is built

Nothing in the runtime: a term that never acts on the flight is what this scope removes. Three things outside it:
- `tools/flightbench/handcalc/rain_props.py`: the tables above from `drone.json`'s blade and `Rain.cs`'s levels.
- **A guard test** (`RainPropsTests`): the same sums in C#, asserting each verdict's inequality with its literal threshold. If the blade, the rain's levels or the rotor speed change so that an effect passes its threshold, the test fails and names it.
- **`flightbench --rain-props`**: the Severe thunderstorm against Sunny at 1 and 3 kg, hover and a 20 m/s cruise, at the storm's lowest, mean and top rates: the flown throttle and current difference (the film's mass, the drops on the body, the wind), and beside it the props' share, labelled "computed, not flown".

What would bring the term back: a published rain test of a small propeller, a measured deposit share at blade speed that puts the mean over 1 %, or a rain level above 60 mm/h. It is then one line in a sub-step, Q_r added to the prop's torque, with the rain goldens re-recorded.

---

## 4. Determinism, randomness, allocations, cost

- **Operations.** Only + − × ÷ √ and `DetMath`'s `Exp`, `Log` and `Cbrt`: powers as Exp(x·Log(y)), T^(3/2) as T·√T. No new transcendental.
- **Randomness.** None. No new stream and no new draw: the air and the pack's start are settings, recorded in the header; the cell's numbers are the file's. The two packs' spread (S7's three samples differ by 1.2 %) moves the bus by under 0.1 % and is not drawn.
- **Allocations.** The air's state, the derived tether table and each pack's tables are made in the constructor. Steady state allocates nothing; `StepPurityTests` and the allocation probe cover the new paths.
- **Step cost** (estimates; the phase timer measures them on AC, PLT-07):

| | Per step | Notes |
|---|---|---|
| The air | 0 | constants only |
| The pack's coefficients | about 0.2 µs | 2 packs × (5 table reads + 2 Exp) |
| The pairs and the losses | about 0.05 µs | 4 sub-steps × 2 packs × 2 pairs |
| The pack's conductance and temperature | about 0.5 µs | Churchill–Bernstein twice, Churchill–Chu once, shared by the two packs |
| Rain on the props | 0 | nothing in the runtime |
| **Total** | **under 1 µs**, 0.3 % of PLT-04's 300 µs | |

---

## 5. Proposed decisions

**D-TBD-a · The air is the flight's: temperature, elevation and humidity.** From the pilot's close-the-physics scope (B2). The setup gains the season (Frost −15 °C, Cold 0 °C, Mild 15 °C, Hot 30 °C: no places) and the field's elevation (0–2000 m); the header records them with the humidity each preset carries. Density follows the ideal-gas law with humidity and viscosity Sutherland's law, each as a ratio to the standard atmosphere's sea-level air, which is the Mild preset at 0 m: that flight keeps every bit of model 112. The ratio scales the rotors' tables with their coefficients held, every induced velocity, the drags, the line's air, the drops' fall and the motors' air; a motor now starts at the air's temperature with its copper and its magnets as cold as it. Frost has no rain. PRD-04 and APP-03 gain the two rows. Predicted and to be tested: the hover's rotor speed × σ^(−½) with its current unmoved, the hover command −2.8 points in Frost and +5.1 at 1500 m with 3 kg, full thrust +5.1 % in Frost and −8.4 % at 1500 m.

**D-TBD-b · What the air does not move, by numbers.** The rotor tables' rpm axis is not re-read at an equal Reynolds number (C_T +0.8 % in Frost at most, under 0.2 point of command, and APC's trend cannot be split between Reynolds and Mach). The Prandtl number is held (0.6 %). The air is the field's at every height flown (−1.1 % at 120 m). Rain does not raise the humidity in the density (0.6 %), so rain flights at the reference keep their bits. The wind's levels are the same at every air. Three viscosities stay three until a re-record. Not modelled at all, and listed for the inventory: frozen ground, the blades' and the sockets' cold brittleness (the blade's own sheet has a −30 °C Charpy row), the fiber's cold stiffness, ice, the season's thermal stability.

**D-TBD-c · The pack is an equivalent circuit with a temperature.** From the scope's B3; supersedes the assumed 12 mΩ and the curve "read by shape" (LA-004, LA-117). Per cell: an open-circuit voltage, the resistance at 0.2 s and two RC pairs (seconds and minutes) on state of charge, all three scaled by one temperature law with an electronic, an electrolyte and a charge-transfer share; a temperature a pack, heated by the resistors' losses and the entropic heat, cooled by the air at the drone's airspeed and the rotors' wash through the wrap, starting at the air's temperature or kept warm at 20 °C. Built from the P50B's data sheet (its impedance rows and its two charts), a same-family pulse dataset and a same-maker circuit table; validated on the sheet's rate chart, its cold curve's recovery and an independent −5 °C pulse ratio, none used to build it. Assumed and said so: the wrap's resistance (the largest unknown), the kept-warm 20 °C, the specific heat until read, the entropic table of a like cell. The linear elements overstate a cold punch's sag if the charge transfer is Tafel-limited; a test on the published pulse series decides whether a Butler–Volmer element is added, and nothing is tuned to pass.

**D-TBD-d · Rain on the props is written off, with numbers.** From the scope's B5. In the hover the drops' momentum on the blades is 0.47–0.75 % of a rotor's torque at the Severe thunderstorm's mean rate (0.28 % at most in Rain) and 0.7–1.2 % at its top rate, 1.45 times those in a 20 m/s cruise; its thrust change is 0.2 %, 10 g; its blade-to-blade unevenness is under 6 % of the own wake's thrust wander. No water film survives 8400 g: what streams off is 6 µm thick and hydraulically smooth. The published heavy-rain airfoil losses are at 16–46 g/m³ and 1000 mm/h, 8–22 times the storm's 2.1 g/m³. Thresholds: 1 % of the hover's current or 1 point of command at a level's mean rate for a mean effect, 10 % of a flown source for a fluctuation. The torque is the one close call (over 1 % at the storm's top rate); it stays out because a per cent of current cannot be seen in a storm and no rain test of a small propeller exists to validate it. Nothing is added to the runtime; a guard test holds the inequalities and a bench prints the storm's throttle and current difference with the props' share beside it. It comes back if such a test is published, a deposit share at blade speed is measured that puts the mean over 1 %, or the rain goes past 60 mm/h: one torque term a rotor, its formula in design 3.2.

---

## 6. What has no data, and what it costs

| No data for | Used instead | Cost to the feel |
|---|---|---|
| The P50B's pulse series (S3 gives one ratio) | the P42A's series (S6) for the time constants, the P50B's sheet for the sizes | the lag's time constant, about 4 s, could be 2–8 s; the size of the sag is the sheet's |
| The data sheet's test conditions (the DC pulse's length, the temperature chart's current, the cooling) | 10 s; 1C, by the 23 °C curve's match; still air with its sensitivity printed | ±10 % on R1 |
| The cell between 0 and −40 °C (the sheet's legend lists −10, −20 and −30 °C and draws no curve for them) | the law between the sheet's 0 °C curve and its −40 °C dip, checked by S3's −5 °C ratio | at −15 °C the resistance is 3–4.5 × the 23 °C value: a cold-soaked punch at 3 kg finds a thrust-to-weight of 1.47–1.73 |
| Cold pulses above 2C for this class | the linear form, with 2.10's check | the cold punch's bus could be 0.5–1 V higher than modelled; the direction is known |
| A wrapped 6S2P pack's conductance to the air under rotors | Churchill–Bernstein on the box, the wash's share by geometry, a wrap resistance of 0.01 m²·K/W in 0–0.04 | the hover's steady rise is 20–40 K at 3 kg over the band; a cold pack's first minutes hardly depend on it |
| The P50B's entropic coefficient | an NCA 18650's table (S8); the P30B's figure to digitise | about 10 % of the heat, its sign changing below 25 % charge |
| The cell's specific heat, read | 1000 J/(kg·K); the sheet's own cut-off curves give 1100 | ±10 % on every warming rate |
| "Kept warm" | 20 °C | the pilot's practice: one qualitative kit question at the gate ("do you keep the packs warm before a winter flight?"), which sets the row's default |
| A rain test of a small propeller with numbers | the momentum sum and the transport airfoils' tests, scaled by water content | none within the thresholds; an abstract from Iowa State (APS DFD 2024) names such tests without figures |
| The deposit share of a drop struck at 12–118 m/s on a blade, and where the deposit goes | the sim's published splash law, the inner half's deposit streamed to the tip as the upper end | a factor of 1.6 on a term that is 0.5 % |
| The ground, the blades, the legs' sockets and the fiber in frost; ice; the season's stability | nothing | Frost flies summer's ground and summer's blades. The largest of these for the feel is the ground: flagged to the contact change |

---

## 7. Files, and where the two other designs meet them

| File | Task | What | Also in |
|---|---|---|---|
| `Runtime/Flight/Air.cs` (new) | 1.1 | the air's spec and state | — |
| `Runtime/Flight/FlightCore.cs` | 1.1, 1.2 | `FlightSetup.Air`, `StartPackTemperature`; the constructor applies the air; the rain's guard | **w26-pid-wobble** (the gyro's path in `Propel`), **w26-contact-step** (the contact phases in `Advance`): the constructor and the setup's fields only here |
| `Runtime/Flight/Propulsion.cs` | 1.1, 1.2 | the constructor's σ; the bus's two source lines and the pack's hooks | **w26-pid-wobble** (the ESC and motor loop in `SubStep`): lines 1051–1054 and 1172–1178 only here |
| `Runtime/Flight/Battery.cs` (new) | 1.2 | the cell's circuit and the pack's temperature | — |
| `Runtime/Flight/FlightState.cs`, `StepTrace.cs` | 1.2 | six state doubles | both others may add fields: append only |
| `Runtime/Flight/DroneSpec.cs` | 1.2 | the `cell` block's parse and build | — |
| `Runtime/Wind/Rain.cs` | 1.1 | the fall speed's ratio | — |
| `Runtime/Tether/TetherTable.cs` | 1.1 | `WithAir` | — |
| `Runtime/Contact/MotorHealth.cs` | 1.1 | the two zeros | w26-pid-wobble reads the motors' temperature; no edit expected |
| `Runtime/Log/LogHeader.cs`, `FlightLogReader.cs`, `FlightReplay.cs`, `LogFormat.cs` | 1.1 (header), 1.2 (header, record) | two entries; the record's 48 bytes | **both others** add entries and record fields: the orchestrator assigns tags, formats and models in landing order (D-072), one change at a time on these files |
| `Runtime/Wind/LensWater.cs`, `PlantWash.cs` | 1.7 | the drawn air | — |
| `assets-src/drone/drone.json` | 1.2 (the block), 1.3 (its numbers) | `packs[].cell` | w26-contact-step may edit the legs' block: different lines |
| `tools/flightbench/Program.cs` | 1.4 | four flags | both others add cases: append only |
| `unity/Assets/_Project/Scripts/UI/SetupScreen.cs`, `App/Session/FlightChoices.cs`, `FlightSession.cs`, `App/LensView.cs`, `App/Plants/FarmlandPlants.cs` | 1.6 | the rows, the store, the session's setup, the drawn air's two call sites | — |
