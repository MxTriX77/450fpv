using System;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// The golden flights. The powered one (p6-flight-core 1.4, 1.5, 1.4b): the repository's drone at its nominal loadout
    /// with its drag and its contacts, in the Windy wind (the field, p7c-wind 1.4), armed by Betaflight's rules and flown 10 s by a scripted
    /// pilot through every part of the controller with the builder's filter chain, propulsion, the motors' asymmetry
    /// (p7b-airframe 1.1, on the seed's draws; the contact flight too), the rotors' vortex rings (1.2; the contact flight
    /// too), their ground effect (1.3; the contact flight too, where it acts), the airframe's modes (1.4; the contact flight
    /// too) and the air (a spin-up, a
    /// climb, roll, pitch and yaw steps, a throttle punch into the ESCs' current limit and a chop, a weave), 300 m up, so
    /// it touches nothing. The contact one (1.6): the drone takes off from the floor under the closed-loop pilot, comes
    /// down on the slow glide path with the sticks held, bounces, and the throttle is cut. Each hash is every step's log
    /// record and events, so it pins the whole state, the controller's included, bit for bit. The suite checks them on
    /// .NET and in Unity's EditMode (Mono), tools/flightbench --golden on .NET Release. A re-record raises
    /// LogFormat.ModelVersion and is audited case by case (CLAUDE.md). Since model 36 (Betaflight's yaw I) every kept audit
    /// against an earlier model flies model 34's yaw I (yawI false, Model34YawI). Since model 40 (the physics integration 2
    /// with p7f-damage) every kept audit of the line's flies without props.blade (WithoutTheBlade, a freshly parsed spec), and
    /// every kept audit of p7f-damage's without the line's mechanisms (no soil, no area laws, model 34's yaw I). Since model 69
    /// (D-086: no airmode, FcSettings.Default's) every kept audit against an earlier model flies Betaflight's airmode on
    /// (airmode true), as every model before 69 did.
    /// </summary>
    public static class GoldenFlights
    {
        public const int PoweredSteps = 10000, ContactSteps = 12000;

        // 1.4: first recorded with LogFormat.ModelVersion 2: 0xED68941C901FBA75.
        // 1.5: re-recorded with ModelVersion 3 (the 992-byte record), audited case by case against model 2's flight on
        // the records' shared 912 bytes: with the air off (no drag, still air, no ESC limit) and the gyroscopic term
        // taken out, every record of all 10 000 steps is bit-identical; then each new term moves the flight from its
        // first step of effect: the gyroscopic moment from step 1133 (0.17 m by 10 s), the rotors' in-plane drag from
        // step 22 (model 2's drone fell 315 m with no drag at all; it now ends 196 m up), the 40 A limit from step
        // 2006 (the roll step's kick), the body's and the coil's drag from step 2, the wind from step 1. Pinned again
        // within model 3 when drone.json's h_force_n_per_m_s was tuned from 0.31 to 0.225 (clip P's cruise pitch);
        // the drone's hash refuses the earlier logs.
        // 1.6, on its own branch: re-recorded with ModelVersion 4 (the 1112-byte record), the contacts in its setup, as
        // 0x798AFECB92E12DB7. Audited: hashed over the records' first 992 bytes (model 3's layout) with its events, the
        // flight was model 3's 0x734CE3306086F5D7 bit for bit: at 196–300 m no shape touches, so the contacts add nothing,
        // not even a signed zero; the 120 appended bytes are zero but for the touching count, which is 0 too.
        // 1.4b, on its own branch: re-recorded with ModelVersion 4 (the 1176-byte record: model 3's 992 bytes, then the
        // filter chain's and the battery's) as 0x3695FC49DCA906DC, audited case by case on the shared 992 bytes: with every
        // filter off and the PID reading the gyro at the loop rather than its two 8 kHz samples' mean (a temporary edit),
        // every record and event of all 10 000 steps is bit-identical to model 3's 0x734CE3306086F5D7. Then each part of
        // the chain moves the motion from its first armed step, 21 (the controller's own state from step 2, D min's
        // filters running disarmed): the 8 kHz mean (0.008 m from the gyro-at-the-loop flight by 10 s), gyro LPF2
        // (0.18 m), LPF1 (2.1 m), the gyro notch (4.3 m), the D term's filters (3.7 m, the builder's whole chain, this
        // golden); the RPM filter from step 164, when the motors pass rpm_filter_min_hz (4.2 m); the dynamic notch
        // (3.5 m). The golden flies the default, sag compensation off; with it at 100 the flight moves from step 21 and
        // ends 38.6 m lower (the motors' top cut by up to 25 % on the 90 % pack).
        // 1.6 and 1.4b merged: re-recorded with ModelVersion 5 (the 1296-byte record: model 3's 992 bytes, 1.6's 120
        // contact bytes, 1.4b's 184 filter bytes), audited against each parent with the other's terms off:
        // - against 1.4b: hashed over 1.4b's layout (the record less the contacts' 120 bytes) with its events, the flight is
        //   1.4b's 0x3695FC49DCA906DC bit for bit (pinned as a test until model 6), the contacts adding nothing 300 m
        //   up, as in 1.6; the contacts' bytes are zero throughout (the touching count 0).
        // - against 1.6: with every filter off and the PID reading the gyro at the loop (1.4b's temporary edit, made again
        //   and reverted), hashed over 1.6's 1112-byte layout with its events, the flight is 1.6's 0x798AFECB92E12DB7 bit
        //   for bit. With the chain on, it moves as 1.4b's did, from step 21.
        //   Model 5: 0x734B61C0C15797BC.
        // 1.7: re-recorded with ModelVersion 6 (the rigid body's midpoint rate, RigidBody.MidpointPasses), audited: with
        // the passes at 0 (a temporary edit, reverted) the flight is model 5's 0x734B61C0C15797BC bit for bit, and over
        // 1.4b's layout 1.4b's 0x3695FC49DCA906DC. With the three passes it moves from step 1 (the first kick off the
        // principal axes); the closed loop holds it to 0.34 mrad of attitude and 32 mm of position by 10 s, 199.4 m up.
        // Model 6: 0x3F13A5CF5DB7DAFD.
        // p7b-airframe 1.0: re-recorded with ModelVersion 7 (drone.json's τ_esc 5 → 0.4 ms), audited: with τ_esc at 5 ms
        // (a temporary test parsing drone.json so, removed) the flight is model 6's 0x3F13A5CF5DB7DAFD bit for bit. At
        // 0.4 ms the records move from the first armed step, 21; the open-loop script drifts 55 mm and 0.16 mrad by the
        // roll step (step 2000), 0.18 m and 7.9 mrad by the chop's end (5500), then the weave carries it to 4.7 m and
        // 0.16 rad by 10 s, 195.1 m up against 199.4; 88 events against 98 (74 CurrentLimit against 84).
        // Model 7: 0xA65FBFBCBCFC5B96.
        // p7b-airframe 1.1: re-recorded with ModelVersion 8 (the 1328-byte record: model 7's 1296 bytes, then the rotors'
        // angles) with the motors' asymmetry in its setup (seed 0x450F: Kv −1.41, −0.80, −2.24, −3.16 %; ESC lags −42, +69,
        // −11, −28 µs; unbalances 0.023–0.077 g·mm). Audited: with the asymmetry off, hashed over model 7's layout with its
        // events, the flight is model 7's bit for bit (a kept test, WithTheAsymmetryOffEachGoldenIsModel7s). With it the
        // records move from the first armed step, 21 (the motors spin up apart): 0.18 m and 7.7 mrad by the roll step
        // (2000), 0.90 m and 39 mrad by the chop's end (5500), 5.3 m and 0.11 rad by 10 s, 194.1 m up against 195.1;
        // 92 events against 88 (78 CurrentLimit against 74: the cold motors reach the limit at other steps).
        // Model 8: 0x08FBAF9331110BE9.
        // p7b-airframe 1.2: re-recorded with ModelVersion 9 (the 1400-byte record: model 8's 1328 bytes, then the rings' 72)
        // with the vortex rings in its setup. Audited: with them off, hashed over model 8's layout with its events, the flight
        // is model 8's bit for bit (a kept test, WithTheRingsOffEachGoldenIsModel8s). With them the records move from step 393:
        // the drone armed 300 m up sinks as the script's throttle ramps (0.47 by 1 s, below its hover), and at step 392 the
        // rear left rotor's descent along its axis reaches 1.04 v_h (3.7 m/s at v_h 3.2 m/s, the Windy air's 0.95 v_h in its
        // plane), the others within 12 steps; the four leave the ring at η 0.2 at steps 2291–2338, as the roll step tilts
        // their axes. 0.24 m and 2.1 mrad apart by the roll step (2000), 1.0 m and 5.1 mrad by the chop's end (5500), 0.94 m
        // and 8.1 mrad by 10 s, 193.2 m up against 194.1 (the ring's lost thrust); 100 events against 92 (the 4 entries and
        // 4 exits).
        // Model 9: 0x5AF86BCB6FD0B3A2.
        // p7b-airframe 1.3: re-recorded with ModelVersion 10 (the 1496-byte record: model 9's 1400 bytes, then the rotors'
        // surfaces and re-ingested wash, 96) with the ground effect in its setup. Audited: with it off, over model 9's layout,
        // the flight is model 9's bit for bit (a kept test, WithTheGroundEffectOffEachGoldenIsModel9s); with it on too (a kept
        // test, ThePoweredGoldenFindsNoSurface): 193-300 m up no ray finds a surface within its 1.02 m, so every gain is 1
        // and the wash 0, not a bit moves; the new bytes hold the sampled ground's distance along each axis and +∞ above.
        // Model 10: 0x0B91602E467653F4.
        // p7b-airframe 1.3c: re-recorded with ModelVersion 11 with the rotors' flapping in its setup (the record's layout
        // unchanged). Audited: with it off, every record and event is model 10's bit for bit (a kept test,
        // WithTheFlappingOffEachGoldenIsModel10s). With it the flight moves from step 21, the first armed step with the rotors
        // turning in Windy's air: by the roll step's end (2500) 191 mm and 34 mrad apart, by 10 s 40.6 m on the open-loop script
        // (the discs tilt away from each gust), 220.3 m up against 193.2; 102 events against 100; armed, no crash.
        // Model 11: 0x9057D18CF741A255.
        // p7b-airframe 1.5: re-recorded with ModelVersion 12, drone.json's packs on the P50B's table to its 2.5 V cut-off.
        // Audited: on model 11's table, every record and event is model 11's bit for bit (the kept test,
        // OnModel11sPackTableEachGoldenIsModel11s). At charge 0.9 both tables give 4.07 V a cell; the first armed draw (step
        // 20) takes the charge into the new table's 0.85–0.90 segment (1.0 V a unit against 0.9), so the packs differ by at
        // most 3.2 mV and the flight by at most 13.9 mm and 0.15 mrad (0.19 mm and 0.004 mrad by the roll step), 220.30 m up
        // against 220.32; the same 102 events, armed, no crash.
        // Model 12: 0x63D668DD01A1E587. p7b-airframe 1.4: re-recorded with ModelVersion 13 (the 1656-byte record), the
        // airframe's modes in its setup. Audited: with the modes off, over model 12's 1496 bytes, every record and event is
        // model 12's bit for bit (the kept test, WithTheModesOffEachGoldenIsModel12s). With them, the flight moves from step 21,
        // its first armed one: the Windy air's drag on the body, relieved through the masses, has set the payload's sling and
        // the coil's mount swinging, and the gyro reads the frame's turn; 73 mm by 2.5 s, 31 m by 10 s on the open-loop script,
        // 227.76 m up against 220.30, armed, no crash.
        // Model 13: 0x0F843363CA8DBFBA. D-050: re-recorded with ModelVersion 14 on the simpler drone (drone.json: the coil
        // beneath, a bottle strapped on top, fitted to the drone model, the rotors' in-plane drag re-tuned to 0.25 for clip P's
        // pitch on its drag), both loads on strapped mounts. Audited against model 13 (temporary edits, removed): with the
        // sling put back, model 13's drone.json (the fixture) flies model 13's three hashes bit for bit, and with the modes off
        // models 7–12's (the kept tests). On model 13's file the strapped payload alone moves the flight from step 1 (the
        // sling's mode, mode_shape0): 74 mm by 2.5 s, 31 m by 10 s on the open-loop script. On D-050's file it moves from
        // step 1 (the Windy air on the new silhouette, position.x): 147 mm by 2.5 s, 1.3 m by 5 s, 31.4 m by 10 s, 220.36 m
        // up against 227.76; 102 events against 134; armed, no crash.
        // Model 14: 0x381ABAE6909C139F. The electronics fit: re-recorded with ModelVersion 15 (drone.json: the stack's box
        // between the plates, the bottle on the upper plate at 0.068 m, the centre of pressure at −0.018 m). Audited against
        // model 14: on model 14's fit (WithModel14Fit, the kept test) all three are model 14's bit for bit. On the fit the
        // flight moves from step 1 (position.x: the Windy air's moment about the lower centre of mass) and keeps its course
        // on the open-loop script: 12 mm by 2.5 s, 0.16 m by 5 s, 1.93 m and 53 mrad by 10 s, 220.65 m up against 220.36;
        // 112 events against 102; armed, no crash.
        // Model 15 on unity/main: 0xCCECAFB7466D6ADE. On p7c-wind's branch, from model 5 (0x734B61C0C15797BC):
        // p7c-wind 1.4: re-recorded with ModelVersion 6 (the 1392-byte record: model 5's 1296 bytes, the stand-in's gust
        // slot now the wind at the body's origin, then the four hubs' winds) in the Windy field, audited case by case
        // against model 5 (35c6432) by flying both models in still air and in a steady 5 m/s from 270° and hashing model
        // 5's 1296 bytes (for steady air less the 24-byte wind slot, which model 5 left 0): every record and event of
        // all 10 000 steps is bit-identical (StillAirPoweredHash below; steady 0x00D35F9AE93901C0 on both). In the Windy
        // field the flight moves from step 1, the wind's first: the field's draws are new (the direction, the strength,
        // the meander, the shifts, the modes), so the stand-in's air is gone; it ends 203.1 m up against 199.4 and
        // 16.6 m from model 5's end.
        // p7c-wind 1.6: re-recorded with ModelVersion 7 (drone.json's rotor in-plane drag 0.225 → 0.044 N per m/s, the
        // only change), audited case by case: on model 6's drone (Model6Drone) both goldens are model 6's pins and the
        // still-air ones model 5's, every record and event (WithModel6sRotorDragTheGoldenFlightsAreModel6s). With the new
        // drag every flight moves from step 21, the first with the hubs moving in their discs' planes through the air
        // (position.x), in the Windy field, in still air and in a steady 5 m/s alike: the open-loop sticks leave the drone
        // tilted and sinking, its discs edgewise to the descent meet 5× less in-plane drag, and it ends 131.2 m up against
        // 203.1 (still air 128.8 against 200.0), 71.9 m from model 6's end.
        // p7c-wind 1.5: re-recorded with ModelVersion 8 (the levels' centres from the cruise, Severe 7.2, Windy 3.6, Calm
        // 1.08 m/s; the wakes, which no golden flies). Audited case by case: with the centres set back to model 7's
        // (5.0 / 2.5 / 0.8, the temporary edit) both goldens are model 7's pins (0x376ECD53376BBC68, 0xCD821FAEE49DF277)
        // and on model 6's drone model 6's (0xBC85ED28D55D2986, 0x3D6092D3121E468A), every record and event, so the wake
        // code and the header's new fields change no flight without obstacles; the still-air pins hold as they are. At
        // model 8's centres the Windy flight moves from step 1, the wind's first: the strength draw is the same uniform
        // draw in a band 1.44 times model 7's. The model-6-drone pins of 1.6's audit fly model 7's centres only, so their
        // standing test went with them (flightbench --golden no longer flies them).
        // p7c-wind 1.7: re-recorded with ModelVersion 9 (rain; the 1448-byte record: model 8's 1392 bytes, then the rain's
        // force, the film and the air at the camera). The golden flies Sunny, and audited case by case: over model 8's
        // 1392 bytes with its events it is model 8's pin (Model8PoweredHash) bit for bit, every record of the 10 000 steps
        // (RainTests.ASunnyFlightIsModel8sBitForBit): a Sunny flight opens no rain stream and adds no film part. Only
        // the new bytes move: the rain's two slots stay 0, and the camera's air is the field's at drone.json's new lens
        // position. RainPoweredHash below pins the same flight in Severe rain.
        // Model 10 on p7c-wind's branch: 0xFF9521B7653C909C.
        // p7c-wind merged with unity/main: re-recorded with ModelVersion 17 (the 1808-byte record: model 5's 1296 bytes with
        // the wind at the body's origin where the stand-in's gust was, p7c-wind's 152, then p7b-airframe's 360), in the Windy
        // field on D-050's drone with p7c-wind 1.6's derived rotor drag (0.044). Audited case by case against each parent with
        // the other's terms off, every record and event of each flight bit for bit:
        // - against p7c-wind's model 10: with the rigid body's midpoint passes at 0 (main's model 6; a temporary edit,
        //   reverted), every airframe mechanism off, the trunk's 5 ms ESC lag and model 11's pack table on model 13's file
        //   (main's models 7 and 12 undone, D-043's layout), its rotor drag 0.044 and p7c-wind's lens (0, −0.005, 0.115),
        //   hashed over p7c-wind's 1448 bytes (the record less p7b-airframe's 360), the powered, contact and rain goldens are
        //   model 10's 0xFF9521B7653C909C, 0xBC4E9FA68E254625 and 0x6E28860F47C45BC1.
        // - against unity/main's model 15: with main's tuned rotor drag (0.25) on the repository's drone, hashed over main's
        //   1656 bytes (the record less p7c-wind's 152), in still air (the kept test, InStillAirTheGoldenFlightsAreModel15s),
        //   in a steady 5 m/s from 270° and in a 4 m/s head gust stepping in at 3 s (the stand-in's gust slot written as it
        //   carried it, −Mean before the onset and 0 after), the powered and contact flights are model 15's, as flown on main's
        //   code with the goldens' air so set (a temporary edit there): still 0xABF47E6E55E48EB8 and 0x557DEBE410FAEEA1, steady
        //   0xC64EBF46E14DCB08 and 0x77E7E0AB78B82E81, stepped 0xFEA7140235016C01 and 0xF5C392DF1CB6E9B8; the tumble is model
        //   15's 0xFB841727FADDC7A7. The field's steady onset and the rotors' inflow seam (RotorInflow) carry main's air.
        // In the Windy field the flight moves from step 1 against either parent (the field's draws against main's stand-in;
        // the midpoint passes against p7c-wind's) and ends 148.18 m up (main's 220.65 m); 106 events; armed, no crash.
        // Model 17: 0x14FA2EF5AE127F25. p7c-wind 1.5's re-grade: re-recorded with ModelVersion 18 (Severe's centre 7.2 → 9.5
        // m/s, Windy's 3.6 → 4.75, Calm's 1.08 → 1.425). Audited: with the centre set back to 7.2 (a temporary edit, reverted)
        // the powered, contact, rain and tumble goldens and the still-air audit are model 17's, every record and event. At
        // 11.5 the Windy flight moves from step 1 (the strength draw, 4.83 m/s in Windy's band) and ends 148.12 m up,
        // 102 events, armed, no crash.
        // Model 18: 0xFE81E38EFCBD2F4E. D-060: re-recorded with ModelVersion 19 (the open field's z0 0.03 → 0.10 m, σ_u/U
        // 0.135 → 0.164). Audited: with z0 0.03 m and σ_u/U 0.135 (a temporary edit, reverted) the powered, contact, rain and
        // tumble goldens are model 18's, every record and event. With class 4's roughness the Windy flight moves from step 1
        // (the turbulence's amplitude and the profile) and keeps its course: armed, no crash, 148.28 m up against 148.12,
        // 2.5 m from model 18's end and within 8 mrad of its attitude. Then the turbulence carried from the 1 m cut to the
        // discs' 0.5 m (ModelVersion 19 still; the branch had not landed): with the cut back at 1 m and 128 and 64 modes (a
        // temporary edit, reverted) every golden is the class-4 step's (powered 0xD28B561A9782C097, contact
        // 0xA05AEB00620769BF, rain 0xCCAE77686A84020E); to 0.5 m the Windy flight moves from step 1 and keeps its course:
        // armed, no crash, 147.90 m up, 0.59 m from the class-4 step's end and within 8.3 mrad.
        // Model 19: 0xA1FF085091A019CD. p7b-airframe 1.3d: re-recorded with ModelVersion 21 (the 1872-byte record, the rotors'
        // wakes in its setup), audited case by case: without the wake, over model 19's 1808 bytes, it is model 19's pin bit
        // for bit, record and events (a kept test, WithoutTheWakeEachGoldenIsModel19s). With it the flight moves from step 24,
        // the first with thrust in Windy's air, and keeps its course: armed, no crash, 156.18 m up against 147.90 and 8.31 m from
        // model 19's end on the open-loop script. The largest interference, 6.8 m/s, falls where its physics says: the first
        // second's fall at low thrust across the crosswind (the discs' net flow near 0, the wakes swept flat across the downwind
        // rotors, out of their rings) and the dive after 6.5 s (28 m/s nearly edgewise).
        // Model 19 on p7b-airframe--micro: 0xA1FF085091A019CD. D-064: re-recorded with ModelVersion 23 (the 1840-byte record:
        // model 19's 1808 bytes, then the rotors' wakes, 32) with the rotors' own wakes in its setup and the motors' resistance,
        // friction and inertia drawn, 0x5073BC74B404B3AA. Audited: without them, over model 19's 1808 bytes, every record and
        // event is model 19's (the kept test, WithoutD064TheGoldenFlightsAreModel19s; 193–300 m up no surface is in reach, so the
        // re-ingested wash's new numbers never act). With them it moves from step 21, the first armed step (the wakes wander from
        // the rotors' first turn; the motors' spreads alone move it from the same step), and keeps its course: armed, no crash,
        // 149.00 m up against 147.90 at 10 s, 1.16 m from model 19's end and within 1.9° of its attitude (the motors' spreads
        // alone: 0.83 m, 0.24°).
        // Model 24 (the physics integration): re-recorded on the 1904-byte record (model 19's 1808 bytes, the interference's 64,
        // the own wake's 32) with both in its setup. Audited against each parent with the other switched off: without the
        // interference, over the micro branch's 1840 bytes, it is that branch's 0x5073BC74B404B3AA bit for bit, record and events
        // (the kept test, WithoutTheInterferenceTheGoldenFlightsAreTheMicroBranchs); without D-064's sources (no own wake, the
        // motors' spreads at 0, the wash on model 19's numbers and its torque at the freestream's inflow) and with the
        // interference's stream back at wake.rotor (temporary switches, reverted), over the first 1872 bytes, the rotor-wake
        // branch's 0x2C064B70711ED0ED; without either, model 19's (the kept test). Against the micro branch's flight it moves
        // from step 25, against the rotor-wake branch's from step 21, the first armed step; it keeps its course: armed, no
        // crash, 157.26 m up against 149.00 and 156.18, 8.26 m and 1.17 m from their ends, within 7.8° and 1.8°. The largest
        // interference 7.04 m/s (6.8 on its branch); each rotor's own wake within 0.129 v_h.
        // Model 22 on p7b-airframe--power: 0xA1FF085091A019CD. D-066: re-recorded with ModelVersion 23 (the class's ESC, no current limit; the
        // published 1.4 A no-load current; the packs 0.88 kg and the electronics 0.24 kg). Audited: on model 22's drone
        // (WithModel22Drone) every golden is model 22's, every record and event (OnModel22sDroneEachGoldenIsModel22s, kept). On
        // model 23's the Windy flight moves from step 1 (the lighter body) and keeps its course on the open-loop script, which
        // the 90 g lighter drone climbs harder: armed, no crash, 153.53 m up against 147.90 at 10 s, 16.7 m from model 22's end,
        // the packs at 0.8941 of 0.9 against 0.8949.
        // Model 25: 0x67788361104F58BB. The power merge (ModelVersion 26): re-recorded with D-066's drone under the
        // interference, D-064 and 1.6c's spring (the exact build, no placement). Audited against each parent with the other
        // side off: on model 22's drone (WithModel22Drone) it is model 25's pin bit for bit, every record and event (the kept
        // test, OnModel22sDroneEachGoldenIsModel25s); without the interference and D-064's sources, over model 19's 1808
        // bytes, the power branch's 0xCC20DE164C858267 (the kept test, WithoutTheIntegrationTheGoldenFlightsAreThePowerBranchs).
        // It moves from step 1 against model 25 (the lighter body) and from step 21, the first armed step, against the power
        // branch's, and keeps its course: armed, no crash, 162.72 m up against 157.26 and 153.53 at 10 s on the open-loop
        // script (the lighter drone climbs harder, as on its branch), 20.1 m and 9.9 m from their ends, within 21° and 7.8°;
        // the packs at 0.8941 of 0.9 (the power branch's 0.8941).
        // Model 31 (p7d-tether 1.6): re-recorded on the 2008-byte record, the fiber's block zero; over model 28's 1904 bytes
        // it is model 28's pin, Model28PoweredHash, bit for bit (the kept test).
        // Model 34: 0x68F588AF6D73D471. Betaflight's yaw I (ModelVersion 36, reference-notes/rate-tracking.md §6): re-recorded
        // with yaw's Ki × 2.5 (pid_init.c pidInitConfig, integrated yaw off). Audited: on model 34's yaw I (Model34YawI) it is
        // model 34's pin, every record and event (the kept test OnModel34sYawIEachGoldenIsModel34s), and every older kept audit
        // holds on it. With the factor the record moves from step 1 (fc.motor_mix_range: the disarmed loop's yaw sum, the
        // motors stopped) and the pose from step 21, the first armed step. On the open-loop script the yaw step (3.5–4.5 s)
        // turns it further, so it ends 5.68 m from model 34's end and within 23.0° of its attitude, 160.72 m up against
        // 162.72; armed, no crash.
        // On p7f-damage (off model 26), model 26: 0x53F1D10489702031. p7f-damage 1.2 (ModelVersion 29): re-recorded with the blades as elements, each blade's
        // factory pitch offset (prop.blade_pitch, ±0.25°) and the flapping's blade inertia from props.blade (2.12e-5 kg·m², the
        // rod's 4.30e-5). Audited (the kept test, WithThePitchOffAndTheRodsInertiaEachGoldenIsModel26s): with the pitch draws
        // off and the rod's inertia, or without props.blade, it is model 26's pin bit for bit, every record and event. Each share
        // alone moves it from step 21, the first armed step: the inertia alone (0x460DEB6D2296C4A2; the flapping's softer
        // blade in Windy's air) by 5.51 m and 4.75° at most by 10 s on the open-loop script, 167.91 m up against 162.72; the
        // pitch alone (0x3351ADE2171E74D3; each rotor's thrust offset and its 1/rev) by 2.29 m and 2.06°, 162.36 m up; both by
        // 5.93 m and 4.69°, 167.60 m up, the pitch moving the inertia's flight by 1.79 m and 1.40°. Armed, no crash, no contact.
        // Model 29: 0xB999E5FDE8815DAC. p7f-damage 1.3 (ModelVersion 35): re-recorded on the 2288-byte record, its blade strikes' 384
        // bytes zero (no disc cuts anything 160–300 m up); over model 29's 1904 bytes model 29's pin, every record and event (the
        // kept test, OverModel29sLayoutEachGoldenIsModel29s).
        // Model 38: 0xF0A7027AE1CD5556 (the line), model 35: 0xC1053CA7562E61AC (p7f-damage). The physics integration 2 with
        // p7f-damage (ModelVersion 40; the code is the parents' together): re-recorded with p7f's blades as elements, their
        // pitch draws and the flapping's blade inertia from props.blade on the line's yaw I. Audited against each parent with
        // the other side off (the kept tests WithoutTheBladeEachGoldenIsModel38s and WithoutTheLineEachGoldenIsModel35s):
        // without props.blade, over the line's 2008 bytes, it is model 38's pin, every record and event, the strikes' block
        // zero; on model 34's yaw I, over p7f's record (the fiber's 104 bytes skipped), model 35's, the fiber's block zero (160–
        // 300 m up no soil, layer, line or cut acts, so the yaw I is the whole of the line's share). With the strikes off it is
        // the same bits (no disc cuts anything). It moves from step 21, the first armed step, against the line's (the blades),
        // and from step 2 against p7f's (the yaw I's disarmed loop; the pose from step 21), and keeps its course: armed, no
        // crash, no contact, 167.03 m up at 10 s against 160.72 and 167.60, 7.88 m and 4.34 m from their ends, within 8.7° and
        // 22.4° of their attitudes; the inertia alone (the pitch off) leaves it 1.95 m apart, the pitch alone (the rod's
        // inertia) 6.78 m.
        // On p7g-legs (off model 26), model 26: 0x53F1D10489702031. p7g-legs 1.1 (ModelVersion 37): re-recorded with the class's plastic legs (drone.json's
        // legs block: the PVC-U legs and skids 6.6 g lighter, each leg's spring derived from its section, 52.3 kN/m). Audited:
        // on model 26's legs (WithModel26Legs) it is model 26's pin bit for bit, every record and event (the kept test,
        // OnModel26sLegsEachGoldenIsModel26s). It moves from step 1 (the lighter body; 300 m up the spring never acts) and
        // keeps its course: armed, no crash, 162.65 m up against 162.72 at 10 s, 273 mm from model 26's end and within 0.33°
        // of its attitude; the packs at 0.8941 of 0.9 (the same).
        // Model 37: 0xCD0A523E1C9B94F8. p7g-legs 1.2 (ModelVersion 39): re-recorded on the 2072-byte record (the legs' state after
        // model 37's 1904 bytes). Audited: over model 37's 1904 bytes it is model 37's pin bit for bit, every record and event,
        // with the legs' side give and their law (it touches nothing 300 m up) and without them (the kept test,
        // WithoutTheFootsGiveEachGoldenIsModel37s); the legs' bytes hold four intact legs at full stiffness, their moment 0.
        // Model 39: 0x4907E4D57EB9EB98. p7g-legs 1.3 (ModelVersion 41): re-recorded on the 2296-byte record (each leg's side give,
        // jaws and hanging fold after model 39's 2072 bytes). Audited: over model 39's 2072 bytes it is model 39's pin bit for bit,
        // every record and event (the kept test, OverModel39sRecordTheFlightsThatTouchNothingAreModel39s); the new bytes hold each
        // leg's side give untouched (the tube's 268 N/m with the anchor in series), the jaws and folds 0.
        // Model 44: 0xDF1D314EF8AD6012 (the line), model 41: 0xCA9A9F3EF97C2118 (p7g-legs). The physics integration 2 with
        // p7g-legs (ModelVersion 46; the code is the parents' together): re-recorded on the 2784-byte record with p7g's PVC-U
        // legs. Audited against each parent with the other side off (the kept tests OnModel26sLegsEachGoldenIsModel44s and
        // WithoutTheLineEachGoldenIsModel41s): on model 26's legs, over the line's 2392 bytes, it is model 44's pin, every record
        // and event; without the line's mechanisms (no props.blade, model 34's yaw I), over p7g's record (the fiber's and the
        // strikes' 488 bytes skipped), model 41's, both blocks zero. It moves from step 1 against the line's (the lighter body:
        // the legs and skids 6.6 g lighter; 300 m up nothing touches) and keeps its course: armed, no crash, no contact, 167.13 m
        // up at 10 s against 167.03, 318 mm from its end and within 0.41° of its attitude; against p7g's from step 3 (the
        // yaw I's disarmed loop, the blades from step 21), 4.67 m and 0.80° from its end (162.65 m up). Every leg intact.
        // Model 46: 0xAE194731E398F0A4. p7g-legs 1.4 (ModelVersion 49): re-recorded on the 2816-byte record (the legs' lean after model 46's 2784
        // bytes). Audited: over model 46's 2784 bytes it is model 46's pin bit for bit, every record and event, the lean zero on every
        // record (it touches nothing; the kept test WithoutTheLeverEachGoldenIsModel48s, flightbench --golden).
        // Model 50 (the legs' lever on the line) keeps it: no line, no carve (WithoutTheFountainEachGoldenIsModel49s).
        // Model 50: 0x32CFEE62D75ECC24. p7f-damage 1.3b (ModelVersion 52): re-recorded on the 2944-byte record (the resting blades' block
        // after model 50's 2816 bytes). Audited: over its first 2816 bytes model 50's pin, every record and event, with the props at
        // rest on and off, the block zero on every record (GoldenFlightTests.WithoutARestingPropEachGoldenIsModel50s): no prop rests
        // on anything in it.
        // Model 58 (p7f-damage 1.5, the motors' bells): re-recorded on the 3040-byte record (the bells' block after 2944). Audited
        // case by case: over its first 2944 bytes model 57's pin (Model57PoweredHash), every record and event, with the bells on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel57s): no motor's band touches anything in it.
        // Model 63 (the physics integration 2 with the bells, 58 merged onto 60): model 58's pin, kept. Audited case by case: over
        // model 57's 2944 bytes model 60's pin (its 57's), every record and event, with the bells on and off, the block zero
        // (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel60s); without the skid's frame and the cuts model 58's pin over the
        // whole record (WithoutTheFrameAndTheCutsEachGoldenIsModel58s).
        // Model 64 (the body over the fountain and D01's canister): re-recorded. Audited case by case: on model 63's drone.json (the
        // old coil, Model63Drone; the line out of the old rear cap, Model63Tether) with the fountain through the body it is model
        // 63's pin (Model63PoweredHash), every record and event (GoldenFlightTests.OnTheOldCoilEachGoldenIsModel63s, flightbench
        // --golden), so the canister is the whole move. It leaves 63's path at the first step (the canister's mass build: the CoM 7 mm lower and 4.6 mm forward,
        // I_yz +1.3 g·m², roll and pitch up 11–12 %) and keeps its climb: 161.54 m up at 10 s against 167.13 (its larger vertical
        // silhouette), 11.1 m from 63's end and 7.25° from its attitude; armed, no contact, no crash.
        // Model 66 (p7f-damage 1.6, the shafts and the bearings): re-recorded on the 3168-byte record (the shafts' block after 3040).
        // Audited case by case: over its first 3040 bytes model 63's pin (Model63PoweredHash), every record and event, with the shafts on and
        // off, the block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel63s): no shaft passes its yield and
        // no bearing its static rating in it.
        // Model 68 (the physics integration 2 with the shafts, 66 merged onto 65): re-recorded on the 3168-byte record. Audited case
        // by case: over its first 3040 bytes model 65's pin (Model65PoweredHash), every record and event, with the shafts on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel65s): no shaft passes its yield and no bearing
        // its static rating on the canister either; on model 63's drone through the body, with the 0-force hold and no blade root, model
        // 66's pin over the whole record (OnModel63sDroneEachGoldenIsModel66s).
        // Model 70 (p7f-damage 1.6b, the motors' heat and dirt, on 68): re-recorded on the 3360-byte record. Audited case by case: without
        // the heat (ContactSpec.MotorHeat off) over its first 3168 bytes model 68's pin (Model68PoweredHash), every record and event, the heat's block
        // zero on every record (GoldenFlightTests.WithoutTheHeatEachGoldenIsModel68s); with it every record moves from the first powered
        // step (the windings take their current's I²R at once).
        // Model 70: 0xFCE8C669C79CF83B.
        // Model 65: 0xB066BF9F2ADF9A09. Model 69 (D-086: no airmode, FcSettings.Default's): re-recorded on 65. Audited case by case:
        // with airmode on it is model 65's pin, every record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel65s,
        // flightbench --golden), so airmode is the whole move. It leaves 65's path at step 21, the first armed loop below half
        // throttle (0.5 + throttle of the mix). Through the steps and the punch it stays within 1.4° (0.9° at 5.5 s); the chop to zero
        // throttle (5.5–6 s: the I term held at zero, half the mix, in Windy air through the rotors' own wash) turns it 93° from
        // 65's attitude by 6 s, and acro holds no attitude, so the weave climbs on another heading: 135.64 m up at 10 s against
        // 161.54, 45.28 m from 65's end; armed, no contact, no crash.
        // Model 73 (the physics integration 2 with D-086's controller, 69 merged onto 70): re-recorded. Audited case by case: with airmode on it is model 70's pin (Model70PoweredHash), every
        // record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel70s, flightbench --golden), so the controller is the
        // whole move against 70; without airmode, the heat off, over model 63's 3040 bytes it is model 69's (Model69PoweredHash;
        // WithAirmodeEachGoldenIsModel65s), so the heat is the whole move against 69. It leaves 70's path at step 21 as 69 left 65's: within 1.4° to
        // 5.5 s (0.9°), the chop turns it 92.8° from 70's attitude by 6 s, and the weave climbs on another heading: 135.50 m up at
        // 10 s against 161.49, 45.40 m from 70's end (69: 135.64, 45.28 m from 65's); armed, no contact, no crash.
        // Model 72 (p7f-damage 1.6's losses: the arms in their plane, the gyro's range): re-recorded on the 3344-byte record. Audited
        // case by case (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel68s): with the clean sensors model 68's pin over its 3168
        // bytes, every record and event, the arms' block zero on every record; with them the flight moves from step 21 (the factory unbalance's 1/rev through the arms: twist at most 0.112°, arm load 0.0032, the gyro's peak 305.1 °/s, inside its 2000), ends 161.5429 m up.
        // Model 73: 0x12B0325673F1A5AC. Model 72: 0x9F6716D436D70F1C.
        // Model 75 (the physics integration 2 with the losses, 72 merged onto 73): re-recorded on the 3536-byte record. Audited
        // case by case: with the clean sensors over its first 3360 bytes model 73's pin (Model73PoweredHash), every record and
        // event, the arms' block zero (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel77s); with airmode on and the heat off,
        // over model 68's 3168 bytes and the arms' block, model 72's pin (Model72PoweredHash; WithAirmodeAndWithoutTheHeatEachGoldenIsModel72s).
        // Against 73 the arms carry the factory 1/rev from step 2 and the path keeps within 1.8 mm and 0.03° (135.4967 m up at 10 s against 135.4976); against 72 it is 73's move against 70 (the chop, 92.6° by 6 s, 45.47 m apart at 10 s); armed, no contact, no crash.
        // Model 75: 0x84E4FA38BA6C213B.
        // Model 76 (D-087, the edgewise flow's thrust and torque): re-recorded on 75's record. Audited case by case: without
        // the edgewise flow (RotorFlappingSpec.EdgewiseThrust off) model 75's pin (Model75PoweredHash), every record and event
        // (GoldenFlightTests.WithoutTheEdgewiseFlowEachGoldenIsModel75s). With it the flight moves from step 21 (the first armed
        // step); the Windy flight and its stick steps gain the edgewise flow's lift: 143.8328 m up at 10 s against 135.4967, at most 13.7° apart.
        // p7b-airframe design 3f (the own wake by flight state, on model 90): re-recorded. Audited case by case: with model 90's own-wake
        // law (Propulsion.HoverWakeLaw) model 90's pin, every record and event (GoldenFlightTests.WithModel90sOwnWakeEachGoldenIsModel90s).
        // With 3f's it moves from step 25 (the first armed steps' climb), 0.5° and 0.08 m by 4 s, ends 143.3913 m up against 143.8328, 0.69 m apart.
        // p7b-airframe design 3g (the own wake's level read off its record, model 94): re-recorded (model 92's level and bound (GoldenFlights.Model92WakeLevel): model 93's pin, every record and event, GoldenFlightTests.WithModel92sWakeLevelEachGoldenIsModel93s);
        // from step 25, at most 0.17 m and 0.37° apart, ends 143.5458 m up against 143.3913.
        // p7b-airframe design 3h (the props' held descent branch both ways, on model 94): re-recorded (model 94's clipped branch (Propulsion.ClippedDescentBranch): model 94's pin, every record and event, GoldenFlightTests.WithTheClippedDescentBranchEachGoldenIsModel94s);
        // from step 50, at most 0.21 m and 0.26° apart, ends 143.7578 m up against 143.5458.
        // p7c-wind design 16 (the field's turbulence by height, on model 98): re-recorded. Audited case by case: with the one-scale field
        // (WindSetup.OneScale) model 98's pin, 0xB55BD5DCB5C7C252 (Model98PoweredHash), every record and event
        // (GoldenFlightTests.WithTheOneScaleFieldEachGoldenIsModel98s). The Windy air moves from step 0: 0.1° and 0.03 m by 2 s,
        // at most 0.23 m and 0.72° apart, the largest body rate 313 °/s against 315, ends 143.9049 m up against 143.7578, 0.21 m apart.
        // w17-four-legs 1.3 (the four legs on their tips, photo W's aluminium legs in printed sockets): re-recorded once; was model 105's 0xD2EC471719F8265B (Model105PoweredHash, kept with the skids' fixture and the switch, OnTheSkidsEachGoldenIsModel105s). It moves by the drone's mass and inertia alone (it touches nothing): the skids and T-joints gone, photo W's aluminium legs in their sockets.
        // Model 112 (w24-flight-fixes 1.2, photo W's canister hang with the centre of mass on the rotors' centre, D-148, D-086; with the w25
        // contact fixes, PR #339): re-recorded once; was model 111's 0x2567FC3BDF3393D7. Audited case by case on temporary worktrees (not kept):
        // with drone.json and tether.json as before 1.2 and the contact code as before #339 every golden is model 111's pin, every record and
        // event; with #339's code on it is still 111's here, so the canister is the whole move (the flight touches nothing). It leaves 111's
        // path at step 1 (the mass build: the CoM from 5.2 mm ahead onto the rotors' centre and 0.39 mm higher, pitch, roll and yaw inertia
        // 2.0, 1.0 and 0.8 % lower, I_yz +1.37 to -0.55 g·m²; the hull's frontal area 0.0263 to 0.0234 m²): 9.6 mm and 1.1° at 1 s, 0.62 m
        // and 4.0° at 4 s, then the Windy weave on another heading, at most 24.5° apart at 7.1 s, 137.70 m up at 10 s against 144.04, 7.90 m
        // from 111's end; armed, no contact, no crash.
        // Model 113 (w26-pid-wobble 1.2, the board's gyro; format 74's record, 3608 bytes): re-recorded once; was model 112's
        // 0x384EF46138EBA04E (Model112PoweredHash, which the flight keeps over 3536 bytes on model 112's gyro). Audited case by case:
        // from step 0 the record's reading (fc.gyro_prev, and the filters, D min, yaw P and dynamic notches it feeds) by the sensor's
        // noise, 0.052 °/s RMS against 112's ramp while it stands (design 10's 0.050); the pose and the ESC commands from step 20, the
        // first command (disarmed, the reading reaches no motor: steps 0-19 are 112's flight bit for bit). The path moves by the
        // reading at the loop's own 8 kHz instants through the chip's two sections and codes (0.95 ms at 10 Hz) in place of 112's ramp
        // (0.63 ms), plus the noise: 0.03 mm and 0.003° at 1 s, 2.7 mm and 0.025° at 4 s, at most 0.117° (8.28 s), 38.1 mm at 10 s;
        // the same Windy weave, the largest body rate 367 °/s both, 137.686 m up against 137.704; armed, no contact, no crash. Split
        // on the same flight: without the noise 33.4 mm and 0.104°, the noise alone 4.8 mm and 0.036°; the ideal gyro (no sensor)
        // 95.5 mm and 0.321°, so the sensor's lag, nearer 112's ramp than none, carries the move.
        // Model 119 (w27-pilot-flight 1.5, the gusts' lognormal cascade, w27-gusts design 2): re-recorded once; was model
        // 117's 0x6B24B15CFC1915D1 (Model117PoweredHash: with model 117's air, WindSetup.Gaussian, the flight is that pin, every record and
        // event, so the cascade is the whole move: GoldenFlightTests.WithModel117sAirEachGoldenIsModel117s). In Windy the record's air
        // moves from step 0; the path 0.10 m and 0.1° by 2 s, 0.44 m by 4 s, at most 1.45° (8 s) and 1.54 m (10 s) apart, the same weave,
        // the largest body rate 365 °/s against 367, 137.751 m up at 10 s against 137.686; armed, no contact, no crash.
        // Model 121 (w27-pilot-flight 1.3d part 1, D-174: the class's plant on three blades, the HQ MacroQuad 10x5x3's tables, its
        // 23.3 g props and 8.0e-5 kg·m² rotor, 0.096 ohm): re-recorded once, on model 119's line before model 120's sockets' friction; was model 119's 0x737C493A9ABB3416 (Model119PoweredHash: with model 119's
        // plant, GoldenFlights.WithModel119sPlant, the flight is that pin, every record and event, so the plant is the whole move:
        // GoldenFlightTests.WithModel119sPlantEachGoldenIsModel119s). The records part from step 0. At the same stick the three-blade plant lifts more: over 1.5-2.0 s
        // the duty 47.83 % both, 7882 rpm against 8539, the bus 47.3 A against 30.9, sinking 2.35 m/s against 5.10; the path 2.3 m and
        // 1.0° apart at 2 s, 9.4 m at 4 s, at most 13.8° (6 s) and 19.2 m (10 s), the largest body rate 328 °/s against 365, 151.723 m
        // up at 10 s against 137.751; armed, no contact, no crash.
        // On model 120's line (the sockets' friction, its goldens held red until w26-contact-step 1.12 re-records them) the flight
        // reads 0x83D4FBE08CF91C8B, and with model 119's plant 0x474D7430B2CC1716, the line's own run bit for bit; the plant's duty, rpm and
        // current over 1.5-2.0 s are the numbers above.
        public const ulong PoweredHash = 0xCD95DD527F84EA8BUL, Model119PoweredHash = 0x737C493A9ABB3416UL, Model117PoweredHash = 0x6B24B15CFC1915D1UL, Model98PoweredHash = 0xB55BD5DCB5C7C252UL, Model90PoweredHash = 0x8106C2D393DFAA8DUL, Model92PoweredHash = 0xC26EFDA0A6C746DFUL, Model94PoweredHash = 0x71571798E9C97719UL;

        // The powered golden in Calm air and Severe rain (p7c-wind 1.7, first recorded with ModelVersion 9): the drops'
        // drag and film on top of the Calm flight, which it leaves from step 1 (the drops' force at rest).
        // Model 10 on p7c-wind's branch: 0x6E28860F47C45BC1. p7c-wind merged with unity/main (ModelVersion 17), audited as the
        // powered flight: with main's terms off it is model 10's bit for bit; on the merge the film holds 9.50 g at 10 s.
        // Model 17: 0x5FA1F49E82CBC0D5. p7c-wind 1.5's re-grade (ModelVersion 18), audited as the powered flight: in Calm's
        // stronger band it moves from step 1; the film holds 9.57 g at 10 s.
        // Model 18: 0xE5D4C472F6CA12D2. D-060 (ModelVersion 19), audited as the powered flight: it moves from step 1 and keeps
        // its course, 148.90 m up against 148.97, 0.58 m from model 18's end; the film holds 9.59 g at 10 s. To 0.5 m it
        // moves from step 1: 148.69 m up, 0.24 m from the class-4 step's end; the film holds 9.60 g.
        // Model 19: 0xB10D9A860D4431C0. p7b-airframe 1.3d (ModelVersion 21), audited as the powered flight: without the wake it
        // is model 19's pin; with it it moves from step 21 and keeps its course, 157.38 m up against 148.69, 8.80 m from model
        // 19's end; the film holds 9.06 g (9.60), its flux on a path a few metres apart.
        // Model 19 on p7b-airframe--micro: D-064 (ModelVersion 23), 0x789866FBE53F0C70, audited as the powered flight (the kept
        // test): it moves from step 21 and keeps its course, 149.95 m up against 148.69, 1.82 m from model 19's end and within
        // 3.3°; the film holds 9.57 g at 10 s against 9.60.
        // Model 24: re-recorded with both, audited as the powered flight (the micro branch's 0x789866FBE53F0C70 without the
        // interference, the kept test; the rotor-wake branch's 0x113E39E1C2C3C447 without D-064 under the temporary switches;
        // model 19's without either). It moves from step 22 against the first and step 21 against the second and keeps its
        // course: 158.09 m up against 149.95 and 157.38, 8.16 m and 0.95 m from their ends, within 7.3° and 1.9°; the film holds
        // 9.11 g at 10 s (9.57 and 9.06).
        // Model 22 on p7b-airframe--power: 0xB10D9A860D4431C0. D-066 (ModelVersion 23), audited as the powered flight: it moves from step 1 and keeps
        // its course, 155.36 m up against 148.69; the film holds 10.28 g at 10 s against 9.60.
        // Model 25: 0x4D876EF3F328F9AD. The power merge (ModelVersion 26), audited as the powered flight (model 25's pin on
        // model 22's drone, the kept test; the power branch's 0xACF1742E51117659 without the integration's sources, the kept
        // test). It moves from step 1 and step 21 and keeps its course: 164.73 m up against 158.09 and 155.36, 19.8 m and 9.8
        // m from their ends, within 19° and 8.0°; the film holds 9.92 g at 10 s (9.11 and 10.28).
        // Model 31 (p7d-tether 1.6): re-recorded on the 2008-byte record, the fiber's block zero; over model 28's 1904 bytes
        // it is model 28's pin, Model28RainHash, bit for bit (the kept test).
        // Model 34: 0x947B8DD37255DDB4. Betaflight's yaw I (ModelVersion 36), audited as the powered flight: on model 34's yaw I
        // it is model 34's pin (the kept test). It moves from step 1 (the record) and step 21 (the pose), and ends 5.26 m from
        // model 34's end and within 23.0°, 162.62 m up against 164.73.
        // On p7f-damage (off model 26), model 26: 0x53B90D4307BF1534. p7f-damage 1.2 (ModelVersion 29), audited as the powered flight (model 26's pin under the
        // kept test's switches): from step 21 the inertia alone (0xD29E350E00C73BA6) moves it by 6.05 m and 5.37° by 10 s, 170.41 m
        // up against 164.73; the pitch alone (0xE9D26813D342FD33) by 1.67 m and 1.16°; both by 6.67 m and 5.71°, 170.63 m up;
        // the film holds 9.67 g at 10 s (9.92), its flux on a path a few metres apart.
        // Model 29: 0x8ABC28AF4D780FF7. p7f-damage 1.3 (ModelVersion 35): the 2288-byte record, the strikes' bytes zero; over model
        // 29's 1904 bytes model 29's pin (the kept test); the film 9.67 g as model 29.
        // Model 38: 0x470AA9C751367BC9 (the line), model 35: 0xA6DB29F570B76DF7 (p7f-damage). The physics integration 2 with
        // p7f-damage (ModelVersion 40), audited as the powered flight (both kept tests): without props.blade model 38's pin
        // over 2008 bytes, on model 34's yaw I model 35's over p7f's record, the strikes off the same bits. It moves from step
        // 21 and step 2 and keeps its course: 169.23 m up against 162.62 and 170.63, 8.09 m and 3.72 m from their ends, within
        // 9.2° and 22.2°; the film holds 9.79 g at 10 s (10.08 and 9.67).
        // On p7g-legs (off model 26), model 26: 0x53B90D4307BF1534. p7g-legs 1.1 (ModelVersion 37), audited as the powered flight (model 26's pin on model
        // 26's legs, the kept test): it moves from step 1 and keeps its course, 164.76 m up against 164.73, 204 mm from model
        // 26's end and within 0.21°; the film holds 9.93 g at 10 s (9.92).
        // Model 37: 0x15C2A0EF0C503D48. p7g-legs 1.2 (ModelVersion 39), audited as the powered flight: over 1904 bytes model 37's
        // pin with the law and without it; the legs' bytes intact.
        // Model 39: 0x5AE2CBA32972DD28. p7g-legs 1.3 (ModelVersion 41), audited as the powered flight: over model 39's 2072 bytes
        // model 39's pin (the kept test, OverModel39sRecordTheFlightsThatTouchNothingAreModel39s); it touches nothing in its 10 s.
        // Model 44: 0x48979FA015B4A693 (the line), model 41: 0x724D775C852F6B48 (p7g-legs). The physics integration 2 with
        // p7g-legs (ModelVersion 46), audited as the powered flight (both kept tests). It moves from step 1 against the line's
        // and keeps its course: 169.24 m up against 169.23, 148 mm from its end and within 0.29°; against p7g's 4.56 m apart
        // (164.76 m up); the film holds 9.80 g at 10 s (9.79 and 9.93).
        // Model 46: 0xED60FDA3FF1868A9. p7g-legs 1.4 (ModelVersion 49): re-recorded on the 2816-byte record (the legs' lean after model 46's 2784
        // bytes). Audited: over model 46's 2784 bytes it is model 46's pin bit for bit, every record and event, the lean zero on every
        // record (it touches nothing; the kept test WithoutTheLeverEachGoldenIsModel48s, flightbench --golden).
        // Model 50 (the legs' lever on the line) keeps it: no line, no carve (WithoutTheFountainEachGoldenIsModel49s).
        // Model 50: 0x19A2E68386BF1DA9. p7f-damage 1.3b (ModelVersion 52): re-recorded on the 2944-byte record (the resting blades' block
        // after model 50's 2816 bytes). Audited: over its first 2816 bytes model 50's pin, every record and event, with the props at
        // rest on and off, the block zero on every record (GoldenFlightTests.WithoutARestingPropEachGoldenIsModel50s): no prop rests
        // on anything in it.
        // Model 58 (p7f-damage 1.5, the motors' bells): re-recorded on the 3040-byte record (the bells' block after 2944). Audited
        // case by case: over its first 2944 bytes model 57's pin (Model57RainPoweredHash), every record and event, with the bells on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel57s): no motor's band touches anything in it.
        // Model 63 (the physics integration 2 with the bells, 58 merged onto 60): model 58's pin, kept. Audited case by case: over
        // model 57's 2944 bytes model 60's pin (its 57's), every record and event, with the bells on and off, the block zero
        // (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel60s); without the skid's frame and the cuts model 58's pin over the
        // whole record (WithoutTheFrameAndTheCutsEachGoldenIsModel58s).
        // Model 64 (the body over the fountain and D01's canister): re-recorded. Audited case by case: on model 63's drone.json (the
        // old coil, Model63Drone; the line out of the old rear cap, Model63Tether) with the fountain through the body it is model
        // 63's pin (Model63RainPoweredHash), every record and event (GoldenFlightTests.OnTheOldCoilEachGoldenIsModel63s, flightbench
        // --golden), so the canister is the whole move. The same flight in Calm and Severe rain: from the first step, 161.79 m up at 10 s against 169.24, 12.2 m and 10.3°
        // from 63's end; the film 11.48 g against 9.80 (the canister's wetted surface, π·D·(L + D/2) of its body against the old coil's).
        // Model 66 (p7f-damage 1.6, the shafts and the bearings): re-recorded on the 3168-byte record (the shafts' block after 3040).
        // Audited case by case: over its first 3040 bytes model 63's pin (Model63RainPoweredHash), every record and event, with the shafts on and
        // off, the block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel63s): no shaft passes its yield and
        // no bearing its static rating in it.
        // Model 68 (the physics integration 2 with the shafts, 66 merged onto 65): re-recorded on the 3168-byte record. Audited case
        // by case: over its first 3040 bytes model 65's pin (Model65RainPoweredHash), every record and event, with the shafts on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel65s): no shaft passes its yield and no bearing
        // its static rating on the canister either; on model 63's drone through the body, with the 0-force hold and no blade root, model
        // 66's pin over the whole record (OnModel63sDroneEachGoldenIsModel66s).
        // Model 70 (p7f-damage 1.6b, the motors' heat and dirt, on 68): re-recorded on the 3360-byte record. Audited case by case: without
        // the heat (ContactSpec.MotorHeat off) over its first 3168 bytes model 68's pin (Model68RainPoweredHash), every record and event, the
        // heat's block zero on every record (GoldenFlightTests.WithoutTheHeatEachGoldenIsModel68s); with it every record moves from the first
        // powered step.
        // Model 70: 0x1B6B2E3BCB21166A.
        // Model 65: 0x5557901256899D95. Model 69 (D-086: no airmode, FcSettings.Default's): re-recorded on 65. Audited case by case:
        // with airmode on it is model 65's pin, every record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel65s,
        // flightbench --golden), so airmode is the whole move. As the powered flight: from step 21, through the chop, 137.03 m
        // up at 10 s against 161.79, 43.32 m from 65's end; the film 11.20 g.
        // Model 73 (the physics integration 2 with D-086's controller, 69 merged onto 70): re-recorded. Audited case by case: with airmode on it is model 70's pin (Model70RainPoweredHash), every
        // record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel70s, flightbench --golden), so the controller is the
        // whole move against 70; without airmode, the heat off, over model 63's 3040 bytes it is model 69's (Model69RainPoweredHash;
        // WithAirmodeEachGoldenIsModel65s), so the heat is the whole move against 69. As the powered flight: from step 21, through the chop (88.5° by 6 s),
        // 136.88 m up at 10 s against 161.67, 43.39 m from 70's end (69: 137.03, 43.32 m).
        // Model 72 (p7f-damage 1.6's losses: the arms in their plane, the gyro's range): re-recorded on the 3344-byte record. Audited
        // case by case (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel68s): with the clean sensors model 68's pin over its 3168
        // bytes, every record and event, the arms' block zero on every record; with them the flight moves from step 21 (twist at most 0.107°, arm load 0.0031, the gyro's peak 304.5 °/s), ends 161.7859 m up.
        // Model 73: 0x2A128CBB8495E059. Model 72: 0x58C73FF5572B0E66.
        // Model 75 (the physics integration 2 with the losses, 72 merged onto 73): re-recorded on the 3536-byte record. Audited
        // case by case: with the clean sensors over its first 3360 bytes model 73's pin (Model73RainPoweredHash), every record and
        // event, the arms' block zero (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel77s); with airmode on and the heat off,
        // over model 68's 3168 bytes and the arms' block, model 72's pin (Model72RainPoweredHash; WithAirmodeAndWithoutTheHeatEachGoldenIsModel72s).
        // Against 73 from step 2, within 2.7 mm and 0.03° (136.8783 m up against 136.8794); against 72 the chop's 88.2° by 6 s, 43.47 m apart at 10 s.
        // Model 75: 0x5CA781F2ADAF639B.
        // Model 76 (D-087, the edgewise flow's thrust and torque): re-recorded on 75's record. Audited case by case: without
        // the edgewise flow (RotorFlappingSpec.EdgewiseThrust off) model 75's pin (Model75RainPoweredHash), every record and event
        // (GoldenFlightTests.WithoutTheEdgewiseFlowEachGoldenIsModel75s). With it the flight moves from step 21; 142.5168 m up at
        // 10 s against 136.8783, at most 15.4° apart.
        // p7b-airframe design 3f: re-recorded, audited as the powered flight (model 90's own-wake law: model 90's pin); from step 22,
        // ends 142.2366 m up against 142.5168, 0.56 m apart.
        // p7b-airframe design 3g (model 94): re-recorded, audited as the powered flight (model 92's level: model 93's pin); from step 22,
        // at most 0.14 m and 0.36° apart, ends 142.2130 m up against 142.2366.
        // p7b-airframe design 3h: re-recorded, audited as the powered flight (model 94's clipped branch: model 94's pin); from step 21, at most 60 mm and 0.13°, ends 142.2677 m up against 142.2130.
        // p7c-wind design 16: re-recorded, audited as the powered flight (the one-scale field: model 98's pin, 0xB99BBA8B544EE74B); the
        // Calm air moves from step 0, at most 86 mm and 0.21° apart, ends 142.3443 m up against 142.2677.
        // w17-four-legs 1.3 (the four legs on their tips, photo W's aluminium legs in printed sockets): re-recorded once; was model 105's 0xA90B2AC7DB9DE1DF (Model105RainPoweredHash, kept with the skids' fixture and the switch, OnTheSkidsEachGoldenIsModel105s). It moves by as the powered golden: the mass and inertia alone.
        // w23-storm-and-rain 1.2 (model 110, design 2.8): the same flight with the Severe thunderstorm's wind (FlyPowered's storm: true),
        // pinned from StormWindTests.TheStormMovesTheRainGoldenAndReplays' print, audited there: without the storm it is RainPoweredHash;
        // with it the records part at step 0 (the storm's slow speed, 0.524 m/s in a lull at the start, turned -13.3°, replaces Calm's
        // 1.449 m/s from the first step), it ends 9.11 m from the rain golden, 144.09 m up, not crashed, and repeats bit for bit.
        // Model 112 (w24-flight-fixes 1.2, the canister's hang): re-recorded once; was model 111's 0x35C5184274AEB6BD. Audited as the powered
        // flight: the canister is the whole move (#339 changes no bit), from step 1, 5.0 mm and 0.73° at 1 s, at most 20.6° apart, 140.86 m
        // up at 10 s against 144.09, 5.06 m from 111's end, not crashed; without the storm it is RainPoweredHash (the test's own audit).
        // Model 113 (w26-pid-wobble 1.2, the board's gyro): re-recorded once; was model 112's 0x56962F880F926790 (Model112StormPoweredHash,
        // kept over 3536 bytes on model 112's gyro). Audited as the powered golden: the reading by the noise from step 0 (0.051 °/s RMS
        // standing), the pose from step 20, the first command; 0.02 mm and 0.002° at 1 s, 2.8 mm and 0.020° at 4 s, at most 0.128°
        // (6.12 s), 17.2 mm at 10 s, 140.857 m up against 140.859, not crashed. Without the noise 6.7 mm and 0.102°, the noise alone
        // 11.1 mm and 0.036°; the ideal gyro 27.9 mm and 0.375°. Without the storm it is RainPoweredHash (the test's own audit).
        // Model 117 (w27-pilot-flight 1.1, D-172: the storm starts in a burst): re-recorded once; was model 116's
        // 0xB0AF29F0C404A9CE (Model116StormPoweredHash: with FlightSetup.StormWithoutBurstStart the flight is that pin, every record
        // and event, so the start is the whole move). Audited in StormWindTests.TheStormMovesTheRainGoldenAndReplays: model 116 read
        // the chain from its own second 0, a lull of 0.524 m/s turned -13.3° (its ramp from -212.4 s, held to 58.1 s) through the
        // whole 10 s; model 117 reads it from the chain's second -2688.9, a burst of 8.057 m/s (U + 6.61) turned 42.8° (its ramp from
        // -318.3 s over 189.6 s, held to 50.1 s) through the whole 10 s. The records part at step 0 (the wind of the first step); at
        // 10 s 147.05 m up against 140.86, the ends 67.36 m apart, neither crashed. Without the storm it is RainPoweredHash.
        // Model 119 (w27-pilot-flight 1.5, the cascade): re-recorded once; was model 117's 0x523705A7E806B864
        // (Model117StormPoweredHash: with WindSetup.Gaussian the flight is that pin, every record and event). Audited in
        // GoldenFlightTests.WithModel117sAirEachGoldenIsModel117s: the burst's air moves from step 0; 0.16 m by 2 s, 0.72 m by 4 s, at
        // most 1.70° and 2.32 m (10 s) apart, the largest body rate 346 °/s against 342, 146.573 m up at 10 s against 147.047, not
        // crashed. The storm's chain is model 117's (the same burst from the chain's second -2688.9). Without the storm it is
        // RainPoweredHash.
        // Model 121 (w27-pilot-flight 1.3d part 1, D-174: the class's plant on three blades, the HQ MacroQuad 10x5x3's tables, its
        // 23.3 g props and 8.0e-5 kg·m² rotor, 0.096 ohm): re-recorded once, on model 119's line before model 120's sockets' friction; was model 119's 0x42B83CE940C3EE45 (Model119StormPoweredHash: with model 119's
        // plant, GoldenFlights.WithModel119sPlant, the flight is that pin, every record and event, so the plant is the whole move:
        // GoldenFlightTests.WithModel119sPlantEachGoldenIsModel119s). The records part from step 0: over 1.5-2.0 s the duty 47.83 % both, 7911 rpm against 8576, the bus
        // 46.8 A against 30.3, sinking 0.69 m/s against 3.71; 2.6 m and 1.1° apart at 2 s, at most 11.1° and 17.3 m, the largest body
        // rate 324 °/s against 346, 159.347 m up at 10 s against 146.573; armed, no contact, no crash. Model 116's read on model 119's
        // plant and air is model 116's pin (StormWindTests.TheStormMovesTheRainGoldenAndReplays).
        // On model 120's line (the sockets' friction, its goldens held red until w26-contact-step 1.12 re-records them) the flight
        // reads 0x251F65EB5E2F2F30, and with model 119's plant 0x7CBDECF8A1F5C885, the line's own run bit for bit; the plant's duty, rpm and
        // current over 1.5-2.0 s are the numbers above.
        public const ulong StormPoweredHash = 0xF4281A6CDE9C30A0UL, Model119StormPoweredHash = 0x42B83CE940C3EE45UL, Model117StormPoweredHash = 0x523705A7E806B864UL, Model116StormPoweredHash = 0xB0AF29F0C404A9CEUL;
        // Model 112 (w24-flight-fixes 1.2, the canister's hang): re-recorded once; was model 111's 0xCE112CE607AD956A. Audited as the powered
        // flight: the canister is the whole move (#339 changes no bit), from step 1, 5.5 mm and 0.74° at 1 s, at most 23.6° apart, 138.80 m
        // up at 10 s against 142.99, 5.95 m from 111's end; armed, no contact, no crash.
        // Model 113 (w26-pid-wobble 1.2, the board's gyro): re-recorded once; was model 112's 0x6063CC9D0647DA5E (Model112RainPoweredHash,
        // kept over 3536 bytes on model 112's gyro). Audited as the powered golden: the reading by the noise from step 0 (0.052 °/s RMS
        // standing), the pose from step 20, the first command; 0.01 mm and 0.001° at 1 s, 2.8 mm and 0.021° at 4 s, at most 0.106°
        // (6.11 s), 18.1 mm at 10 s, 138.793 m up against 138.796; armed, no contact, no crash. Without the noise 18.0 mm and 0.095°, the
        // noise alone 8.1 mm and 0.021°; the ideal gyro 35.8 mm and 0.345°.
        // Model 119 (w27-pilot-flight 1.5, the cascade): re-recorded once; was model 117's 0xEC983FE6CA6F4490
        // (Model117RainPoweredHash: with WindSetup.Gaussian the flight is that pin, every record and event). Audited in
        // GoldenFlightTests.WithModel117sAirEachGoldenIsModel117s: Calm's air moves from step 0; 0.02 m by 2 s, 0.11 m by 4 s, at most
        // 0.26° and 0.34 m (10 s) apart, the largest body rate 361 °/s both, 138.764 m up at 10 s against 138.793; armed, no contact,
        // no crash.
        // Model 121 (w27-pilot-flight 1.3d part 1, D-174: the class's plant on three blades, the HQ MacroQuad 10x5x3's tables, its
        // 23.3 g props and 8.0e-5 kg·m² rotor, 0.096 ohm): re-recorded once, on model 119's line before model 120's sockets' friction; was model 119's 0x0AD3D9A6013E16A4 (Model119RainPoweredHash: with model 119's
        // plant, GoldenFlights.WithModel119sPlant, the flight is that pin, every record and event, so the plant is the whole move:
        // GoldenFlightTests.WithModel119sPlantEachGoldenIsModel119s). The records part from step 0: over 1.5-2.0 s the duty 47.83 % both, 7851 rpm against 8520, the bus
        // 47.8 A against 31.2, sinking 3.61 m/s against 6.17; 2.2 m and 0.3° apart at 2 s, at most 10.6° and 15.6 m, the largest body
        // rate 334 °/s against 361, 149.214 m up at 10 s against 138.764; armed, no contact, no crash.
        // On model 120's line (the sockets' friction, its goldens held red until w26-contact-step 1.12 re-records them) the flight
        // reads 0x03E063F2C9A2F37B, and with model 119's plant 0x9E908EE681C5B774, the line's own run bit for bit; the plant's duty, rpm and
        // current over 1.5-2.0 s are the numbers above.
        public const ulong RainPoweredHash = 0xA839E036C51DECFBUL, Model119RainPoweredHash = 0x0AD3D9A6013E16A4UL, Model117RainPoweredHash = 0xEC983FE6CA6F4490UL, Model98RainPoweredHash = 0xB99BBA8B544EE74BUL, Model90RainPoweredHash = 0x94CF8CDFA5E5E538UL, Model92RainPoweredHash = 0x1E65DE44C92861ECUL, Model94RainPoweredHash = 0x78EC41F77E2DC817UL;

        /// <summary>The merge's audit against unity/main (GoldenFlightTests.InStillAirTheGoldenFlightsAreModel15s): main's
        /// model 15 in still air over its 1656-byte layout, the powered golden (pinned from main's code with its air set still,
        /// a temporary edit), and its tumble's pin. The contact flight's model 15 pin, 0x557DEBE410FAEEA1, holds with the stick
        /// anchor at the contact point; with 1.6c's stick spring on the slip (p6-flight-core--landing's model 23, its kept
        /// test there) it is 0x78A919AAD7858813: 5 impacts, no crash, at rest at the same 0.2518 m, 0.38 mm aside. Since model
        /// 24 both need D-064's wash off, which has no switch, so both are temporary-edit audits (ContactHash's notes).</summary>
        public const ulong Model15StillPoweredHash = 0xABF47E6E55E48EB8UL, Model15TumbleHash = 0xFB841727FADDC7A7UL;

        /// <summary>The audit against model 28 (GoldenFlightTests.OverModel28sRecordEachGoldenIsModel28s, p7d-tether 1.6): model
        /// 28's 1904-byte record (the record less the fiber's 104-byte block at its end) and its pins, which every golden flown
        /// without the line keeps bit for bit, its fiber block zero on every record (the line's code changes no flight
        /// without it: the airframe modes' rebuild, the cable chain's spool and the flight's line are all off). Since model 34
        /// the contact and range goldens fly p7a-ground's soil and area laws, so they keep these pins without them.</summary>
        public const int Model28Layout = LogFormat.Model28StepSize;
        public const ulong Model28PoweredHash = 0x53F1D10489702031UL, Model28ContactHash = 0xAAEA31DBFBB13710UL, Model28RangeHash = 0xC79B60F487AEB8B6UL,
            Model28RainHash = 0x53B90D4307BF1534UL, Model28TumbleHash = 0xBCBD33E6B6A94844UL;

        /// <summary>The audits against model 19 (GoldenFlightTests.WithoutTheWakeEachGoldenIsModel19s, p7b-airframe 1.3d, and
        /// WithoutD064TheGoldenFlightsAreModel19s, D-064): model 19's 1808-byte record (the record less the interference's 64
        /// bytes and the own wake's 32 at its end) and its pins, which each golden flown without the interference, or without
        /// D-064's sources, keeps bit for bit.</summary>
        public const int Model19Layout = 1808;
        public const ulong Model19PoweredHash = 0xA1FF085091A019CDUL, Model19ContactHash = 0x8C1E6B066F143A67UL,
            Model19RainHash = 0xB10D9A860D4431C0UL, Model19TumbleHash = 0x2A0283BBFE59FD84UL;

        /// <summary>p7f-damage 1.3's audit against model 29 (GoldenFlightTests.OverModel29sLayoutEachGoldenIsModel29s): model 29's
        /// 1904-byte record (the record less the blade strikes' 384 bytes at its end) and its pins, which each golden whose discs
        /// cut nothing keeps bit for bit; every older kept audit hashes over it too.</summary>
        public const int Model29Layout = 1904;
        public const ulong Model29PoweredHash = 0xB999E5FDE8815DACUL, Model29RainPoweredHash = 0x8ABC28AF4D780FF7UL,
            Model29ContactHash = 0xFC78C0BDDEFA2725UL, Model29RangeHash = 0x8F038B8AAEC425E7UL, Model29TumbleHash = 0xBCBD33E6B6A94844UL;

        /// <summary>The physics integration 2 with p7f-damage (model 40), its audit against the line (GoldenFlightTests.
        /// WithoutTheBladeEachGoldenIsModel38s): the line's model 38 record, its first 2008 bytes (the record less the blade
        /// strikes' 384 at its end), and its pins, which every golden flown on a drone.json without props.blade keeps bit for
        /// bit, every record and event, the strikes' block zero on every record.</summary>
        public const int Model38Layout = LogFormat.Model38StepSize;
        public const ulong Model38PoweredHash = 0xF0A7027AE1CD5556UL, Model38RainPoweredHash = 0x470AA9C751367BC9UL,
            Model38ContactHash = 0xEA8C1FA9BBE6A19EUL, Model38RangeHash = 0x5133425038BAA44EUL, Model38TetherHash = 0x318B90FF21403E3BUL,
            Model38TumbleHash = 0x3FD62A50B3AF6C84UL;

        /// <summary>The physics integration 2 with p7g-legs (model 46), its audit against the line (GoldenFlightTests.
        /// OnModel26sLegsEachGoldenIsModel44s): the line's model 44 record, its first 2392 bytes (the record less the legs' 392 at
        /// its end), and its pins, which every golden flown on model 26's legs (WithModel26Legs: no side give, no failure law,
        /// the 10 kN/m spring) keeps bit for bit, every record and event.</summary>
        public const int Model44Layout = LogFormat.Model44StepSize;
        public const ulong Model44PoweredHash = 0xDF1D314EF8AD6012UL, Model44RainPoweredHash = 0x48979FA015B4A693UL,
            Model44ContactHash = 0xC3FBF4393BE70692UL, Model44RangeHash = 0xF6BBC45EC751E45FUL, Model44TetherHash = 0x40D840364F986978UL,
            Model44TumbleHash = 0x4C96AAB4C5453484UL;

        /// <summary>p7g-legs 1.4 (model 49), its audit (GoldenFlightTests.WithoutTheLeverEachGoldenIsModel48s): model 46's record,
        /// its first 2784 bytes (the record less the legs' lean at its end), and its pins, which every golden flown with the lever
        /// off (WithoutTheLever: ContactSpec.LegLeverLength 0, 1.3's linear softening) keeps bit for bit, every record and event,
        /// the lean zero.</summary>
        public const int Model46Layout = LogFormat.Model46StepSize;
        public const ulong Model46PoweredHash = 0xAE194731E398F0A4UL, Model46RainPoweredHash = 0xED60FDA3FF1868A9UL,
            Model46ContactHash = 0x1AAB934D74816482UL, Model46RangeHash = 0x5CB64C5900F44C2BUL, Model46TetherHash = 0xFE34B0491C406118UL,
            Model46TumbleHash = 0x24B0961BC802C1D3UL;

        /// <summary>p7f-damage 1.3b (model 52), its audit (GoldenFlightTests.WithoutARestingPropEachGoldenIsModel50s): model 50's
        /// record, its first 2816 bytes (the record less the resting blades' block at its end), and its pins, which every golden
        /// keeps bit for bit, every record and event, with the props at rest on (no golden's prop rests on anything) and off, the
        /// block zero.</summary>
        public const int Model50Layout = LogFormat.Model50StepSize;

        /// <summary>p7f-damage 1.5 (model 58), its audit (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel57s): model 57's record, its
        /// first 2944 bytes (the record less the bells' block at its end), and its pins, which every golden keeps bit for bit, every
        /// record and event, with the bells on (no golden's motor band touches anything) and off (ContactSpec.MotorBell), the block
        /// zero.</summary>
        public const int Model57Layout = LogFormat.Model57StepSize;
        public const ulong Model57PoweredHash = 0x559EE43EC0D39E24UL, Model57RainPoweredHash = 0x94E95E58184745A9UL,
            Model57ContactHash = 0x23F1CAAA06836829UL, Model57RangeHash = 0x05FA9D844690C592UL, Model57TetherHash = 0x194E6D87B0555391UL,
            Model57TumbleHash = 0x5BAE982A96C6A953UL;

        /// <summary>The physics integration 2 with the bells (model 63), its audits: model 60's pins (the skid's frame on the cuts)
        /// over model 57's 2944 bytes, which every golden keeps with the bells on and off (GoldenFlightTests.WithoutTheBellsEach
        /// GoldenIsModel60s; powered, rain and tumble are 57's, unmoved since), and p7f-damage 1.5's model 58 pins on the 3040-byte
        /// record, which every golden flown without the skid's frame and the cuts keeps (WithoutTheFrameAndTheCutsEachGoldenIsModel58s).</summary>
        public const ulong Model60PoweredHash = Model57PoweredHash, Model60RainPoweredHash = Model57RainPoweredHash,
            Model60ContactHash = 0x443F8EB0FF6F0258UL, Model60RangeHash = 0x5AB70E46CC936BE0UL, Model60TetherHash = 0xA1C51B2FC6318AC2UL,
            Model60TumbleHash = Model57TumbleHash;
        public const ulong Model58PoweredHash = 0xFCDD4AE45B2094A4UL, Model58RainPoweredHash = 0x4A34B87D8D3CB8A9UL,
            Model58ContactHash = 0x35986B0BD8AEDDA9UL, Model58RangeHash = 0x1F8DB2FB55133D92UL, Model58TetherHash = 0x87866B2D06B0F191UL,
            Model58TumbleHash = 0xA07B024ABF6C7DD3UL;

        /// <summary>p7f-damage 1.6 (model 66), its audit: model 63's record, its first 3040 bytes (the record less the shafts' block at
        /// its end; model 63's pins are with the old coil below). Since model 68 (66 merged onto 65) the record the audits of 63, 64
        /// and 65 fly over.</summary>
        public const int Model63Layout = LogFormat.Model63StepSize;

        /// <summary>The goldens at model 65 (the physics integration 2 with the fiber's chain fixes, on the canister), over model 63's
        /// 3040 bytes, which every golden keeps bit for bit, every record and event, with the shafts on (no golden's shaft passes its
        /// yield, no bearing its static rating) and off (ContactSpec.MotorShaft), the shafts' block zero:
        /// GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel65s. Since model 73 (D-086's controller on the line) flown with Betaflight's
        /// airmode on, as model 65 flew; that is also model 69's audit against 65 (GoldenFlightTests.WithAirmodeEachGoldenIsModel65s).</summary>
        public const ulong Model65PoweredHash = 0xB066BF9F2ADF9A09UL, Model65RainPoweredHash = 0x5557901256899D95UL,
            Model65ContactHash = 0x1CA80F585605010CUL, Model65RangeHash = 0xC58CD318318B665FUL, Model65TetherHash = 0xEC47127E19B6CF53UL,
            Model65TumbleHash = 0xA96AB25DE2391ED7UL;

        /// <summary>The goldens at model 69 (D-086's controller, unity/physics/physics-integration-2--esc-airmode, on 65: no airmode),
        /// which every golden keeps over model 63's 3040 bytes without the motors' heat (the shafts' and the heat's blocks zero), every
        /// record and event, airmode off and the shafts on: GoldenFlightTests.WithAirmodeEachGoldenIsModel65s (airmode on: 65's). The tumble has no controller (Model65TumbleHash).</summary>
        public const ulong Model69PoweredHash = 0x93D4D1BDB2401A3AUL, Model69RainPoweredHash = 0xF1CE7685204053A8UL,
            Model69ContactHash = 0xF6D691B7F343B9B3UL, Model69RangeHash = 0xF596683309EC0C82UL, Model69TetherHash = 0x0173580B6CA55F76UL;

        /// <summary>The goldens at model 66 (p7f-damage 1.6, the shafts and the bearings, on 63), over the whole 3168-byte record, which
        /// every golden keeps bit for bit, every record and event, on model 63's drone.json (the old coil, Model63Drone, its line out of
        /// the old rear cap: Model63Tether), the fountain through the body (FlightSetup.TetherFountainThroughBody), the known-wrong
        /// 0-force hold (FlightSetup.TetherZeroForceHold: 63's chain) and no blade root (ContactSpec.BladeRoot off):
        /// GoldenFlightTests.OnModel63sDroneEachGoldenIsModel66s.</summary>
        public const ulong Model66PoweredHash = 0xC4D5C624C30E66A4UL, Model66RainPoweredHash = 0x588D9ABDBC72E0A9UL,
            Model66ContactHash = 0xFFFBEA9CDA89C058UL, Model66RangeHash = 0x6814962E6FCE6760UL, Model66TetherHash = 0xDD00954720F14CC2UL,
            Model66TumbleHash = 0xDDA88F905E375BD3UL;

        /// <summary>p7f-damage 1.6b (model 70) and 1.6's losses (model 72), their audits: model 68's record, its first 3168 bytes
        /// (the record less the heat's and the arms' blocks), which the audits of 68 and older fly over, the motors' heat off and
        /// the clean sensors (CleanSensors).</summary>
        public const int Model68Layout = LogFormat.Model68StepSize;

        /// <summary>The goldens at model 68 (the physics integration 2 with the shafts), over its whole 3168-byte record, which every golden
        /// keeps bit for bit, every record and event, without the motors' heat and dirt (ContactSpec.MotorHeat off), with the clean
        /// sensors and airmode on, the heat's and the arms' blocks zero: GoldenFlightTests.WithoutTheHeatEachGoldenIsModel68s (70's
        /// audit) and WithTheCleanSensorsEachGoldenIsModel68s (72's), the same flights since model 75. Model 68's tumble flies no rotor,
        /// so it keeps its pin over those bytes either way.</summary>
        public const ulong Model68PoweredHash = 0x9A30E334BF1CE809UL, Model68RainPoweredHash = 0xF6F5495C2A88B995UL,
            Model68ContactHash = 0xDB9CD4249127070CUL, Model68RangeHash = 0xA5D9361E8D1C945FUL, Model68TetherHash = 0xA77A4DEF62161B53UL,
            Model68TumbleHash = 0x3280F96176B5ACD7UL;

        /// <summary>The climb after a pitch-back (model 76, D-087), its audit against model 75: every golden flown without the edgewise
        /// flow's thrust and torque (RotorFlappingSpec.EdgewiseThrust off; Edgewise) keeps model 75's pins bit for bit, every record
        /// and event: GoldenFlightTests.WithoutTheEdgewiseFlowEachGoldenIsModel75s. The record is 75's; the tumble flies no rotor.</summary>
        public const ulong Model75PoweredHash = 0x84E4FA38BA6C213BUL, Model75RainPoweredHash = 0x5CA781F2ADAF639BUL,
            Model75ContactHash = 0x7F03EE80D3FB7004UL, Model75RangeHash = 0x83DA30D19B802F9FUL, Model75TetherHash = 0xF792F9225BCA52E9UL;

        /// <summary>The physics integration 2 with the losses (model 75), its audit against model 73: model 73's record, its first 3360
        /// bytes (the record less the arms' block at its end), over which every golden flies the clean sensors (CleanSensors: a layout
        /// short of Model112Layout) with the heat on and airmode off, and keeps model 73's pins bit for bit, every record and event:
        /// GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel77s.</summary>
        public const int Model73Layout = LogFormat.Model73StepSize;
        public const ulong Model73PoweredHash = 0x12B0325673F1A5ACUL, Model73RainPoweredHash = 0x2A128CBB8495E059UL,
            Model73ContactHash = 0x04F84E056E6150DBUL, Model73RangeHash = 0x89C0E49CE8BBAA43UL, Model73TetherHash = 0x7A7BF412F172A41BUL,
            Model73TumbleHash = 0x5431D1EB9A8701D7UL;

        /// <summary>Its audit against model 72 (p7f-damage 1.6's losses, on 68): model 72's record is this one's first 3168 bytes and its
        /// last 176 (the arms' block), so a hash skips the heat's 192 bytes at Model68Layout (HeatSkip); every golden flown so with
        /// airmode on and the heat off (ContactSpec.MotorHeat), the arms and the gyro's range on, keeps model 72's pins bit for bit,
        /// every record and event: GoldenFlightTests.WithAirmodeAndWithoutTheHeatEachGoldenIsModel72s.</summary>
        public const int HeatSkip = LogFormat.Model73StepSize - LogFormat.Model68StepSize;
        public const ulong Model72PoweredHash = 0x9F6716D436D70F1CUL, Model72RainPoweredHash = 0x58C73FF5572B0E66UL,
            Model72ContactHash = 0x63DB5A624E7CD561UL, Model72RangeHash = 0xC6B3FFB9461F5871UL, Model72TetherHash = 0xC2BD29DB9E191B37UL,
            Model72TumbleHash = 0xB4B9AFE7B9B45D17UL;

        /// <summary>The goldens at model 70 (the physics integration 2 with the motors' heat), which model 70's drone.json (Model70Drone)
        /// with model 70's exit, lip and peel (Model70Tether) keeps bit for bit, every record and event:
        /// GoldenFlightTests.WithTheOldExitAndPeelEachGoldenIsModel70s; with Betaflight's airmode on since model 77 (73's controller).
        /// Every kept audit of models 64–70 flies that drone since model 74. Model 74 kept every one of them but the tether's
        /// (Model74TetherHash), which every golden keeps on the repository's drone.json with airmode on (GoldenFlightTests.
        /// WithAirmodeEachGoldenIsModel74s).</summary>
        public const ulong Model70PoweredHash = 0xFCE8C669C79CF83BUL, Model70RainPoweredHash = 0x1B6B2E3BCB21166AUL,
            Model70ContactHash = 0x156940B66C279FBBUL, Model70RangeHash = 0x19A3439000A1E46CUL, Model70TetherHash = 0x7A350488F265056CUL,
            Model70TumbleHash = 0x5431D1EB9A8701D7UL;

        /// <summary>The tether golden at model 74 (p7d-tether 1.8, the bent nozzle, on 70); model 74's other goldens are model 70's.</summary>
        /// <summary>The goldens at model 105 (the stems' push on the parts, the last on skids), which model 105's drone on its skids
        /// (SkidsDrone, drone_skids.json; its contacts the half-skids' law, ContactSpec.LegTips off) keeps bit for bit, every record and event:
        /// GoldenFlightTests.OnTheSkidsEachGoldenIsModel105s (w17-four-legs 1.3).</summary>
        public const ulong Model105PoweredHash = 0xD2EC471719F8265BUL, Model105RainPoweredHash = 0xA90B2AC7DB9DE1DFUL,
            Model105ContactHash = 0x6E2473430C3C1DA3UL, Model105RangeHash = 0xDD454936B339DBE3UL, Model105TetherHash = 0x86F63CCC975F747EUL,
            Model105TumbleHash = 0x2BDEED11E769F217UL;

        /// <summary>Model 112's record (w26-pid-wobble 1.2, format 73: the record before the loop's terms) and its goldens, which every
        /// golden flown over it keeps on model 112's gyro (FlightSetup.Gyro null: Model112Gyro), every record and event:
        /// GoldenFlightTests.OnModel112sGyroEachGoldenIsModel112s. Each golden's default layout, so every kept audit flies model 112's
        /// gyro; the current pins fly LogFormat.StepSize. Frozen at the board's gyro's re-record (model 113) as model 112's audited
        /// pins (w24-flight-fixes 1.2 and the w25 contact fixes). The range's is model 112's flight, 0x8D0D6E817EA1CE40 (its audit at
        /// RangeHash). The capsule-carry fix (w26-contact-step 1.14) kept #339's carry and moved no golden, so it stays model 112's
        /// flight; since model 116 (1.17) it is flown with model 115's nearest face in the straw (ContactSpec.LayerFace off), which
        /// leaves it from step 7741. Since model 117 (w27-pilot-flight 1.1) the storm's is flown with model 116's read of the storm
        /// (FlightSetup.StormWithoutBurstStart).</summary>
        public const int Model112Layout = LogFormat.Model112StepSize;

        /// <summary>Model 123's record (format 74, w26-air-and-battery 1.2: the record before the packs' cells), over which a golden flown
        /// on packs without their cell blocks (Model123Packs) keeps model 123's bits: the board's gyro, the intermittent wind, the
        /// three-blade plant and the contacts in passes on, the packs model 123's. Its pins are each golden of the line at 1d85fded
        /// (model 123), flown over its whole 3608-byte record before the cells, its own run there (a temporary probe on the line: the
        /// powered, rain, storm, contact, range and tether pins still red there until w26-contact-step 1.12 re-records them, the tumble
        /// its pin). CellModelTests.APackWithoutTheBlockFliesModel123's.</summary>
        public const int Model123Layout = LogFormat.Model123StepSize;

        public const ulong Model123PoweredHash = 0x83D4FBE08CF91C8BUL, Model123RainPoweredHash = 0x03E063F2C9A2F37BUL,
            Model123StormPoweredHash = 0x251F65EB5E2F2F30UL, Model123ContactHash = 0xCA830198DE266F1BUL, Model123RangeHash = 0x1710359EA6594CF8UL,
            Model123TetherHash = 0x8636735A180A4F15UL, Model123TumbleHash = 0xE6371B241EB68F24UL;

        /// <summary>Model 124's record (format 75, w27-pilot-flight 1.3d's second part: the record before the third blade), over which a
        /// golden flown on the two-blade sheet (Model124Sheet) keeps model 124's bits, the packs on their cells. Its pins are each golden
        /// of the line at 8316370d (model 124) over its whole 3656-byte record, its own run there (a temporary probe on the line, whose
        /// pins stay red until w26-contact-step 1.12 re-records them). GoldenFlightTests.WithTheTwoBladeSheetEachGoldenIsModel124s.</summary>
        public const int Model124Layout = LogFormat.Model124StepSize;
        public const ulong Model124PoweredHash = 0x9B2B2991D4ECB1EDUL, Model124RainPoweredHash = 0xAE2DD7FA6D6842AEUL,
            Model124StormPoweredHash = 0xDE0B2C4E8C6193D0UL, Model124ContactHash = 0x52074444291577DAUL, Model124RangeHash = 0x1A4308A4401EA570UL,
            Model124TetherHash = 0x6E923D3AFD46711CUL, Model124TumbleHash = 0xAF4D3382040338A4UL;

        /// <summary>Model 126's record (format 76, w27-pilot-flight 1.6a: the record before the ESCs' modes), over which a golden flown on
        /// model 126's ESC (Model124Esc) keeps model 126's bits: the three-blade sheet and all before it on. Its pins are each golden of
        /// the three-blade sheet at 457cab5f (model 126) over its whole 3912-byte record, its own run there (a temporary probe on that
        /// commit). GoldenFlightTests.OnModel126sEscEachGoldenIsModel126s; the current pins stay held for w26-contact-step 1.12's re-record.
        /// Audited case by case on model 127: with the switch each is 126's run, so the ESC's start (0.1 s with every FET off, then 15
        /// electrical revolutions at no more than 2 % of duty) is the whole move, each from its first armed step (126's in brackets):
        /// - contact, tether (0x2D0C399692C49F67, 0x55BD49DE32723A61): the last rotor passes the idle 0.649 s after the arm (0.015 s: the
        ///   script throttles up at once) and the drone has risen 0.1 m at 0.926 s (0.284 s); at most 0.90 m and 1.3° apart; the same rest.
        /// - range (0x78DE68D8F22BF714): the same start, 0.1 m at 0.870 s (0.272 s); at most 0.88 m and 1.6° apart; the same rest.
        /// - powered, rain, storm (0xC8767BE318735761, 0xEDC9F3BB5E359EF0, 0x5E2F03AB78823CD0): armed in free fall 300 m up; the idle 0.696,
        ///   0.648 and 0.695 s after the arm (0.215, 0.200, 0.210). Until the rotors run nothing holds the attitude, so the wind tips the
        ///   drone, and the open-loop sticks fly from there: at most 23.0°, 4.1° and 54.2°, and 21.4, 3.0 and 51.2 m, apart, ending
        ///   20.2 m higher, 0.3 m higher and 39.0 m lower.
        /// The tumble flies no rotor and keeps its run.</summary>
        public const int Model126Layout = LogFormat.Model126StepSize;
        public const ulong Model126PoweredHash = 0x81020815E2C710A6UL, Model126RainPoweredHash = 0x6F08EBDC029F5D94UL,
            Model126StormPoweredHash = 0xC616B784338314DDUL, Model126ContactHash = 0x20539F96941011C9UL, Model126RangeHash = 0xF2AC90CB310D0AC8UL,
            Model126TetherHash = 0x302E1E5058146B15UL, Model126TumbleHash = 0x92DCA2C0F7D3E8A4UL;

        /// <summary>Model 127's record (format 77, w27-pilot-flight 1.9e: the record before the ESCs' clocks), the first a golden flies over on
        /// the firmware's rules and the last on 1.6a's (WithModel127sEsc), where it keeps model 127's bits. Its pins are each golden of the line at
        /// c26d1e10 (model 127) over its whole 3920-byte record, its own run there (`fb --golden` on that commit, and the storm's by
        /// GoldenFlightTests.OnModel126sEscEachGoldenIsModel126s's print). GoldenFlightTests.OnModel127sEscEachGoldenIsModel127s; the current pins stay held for
        /// w26-contact-step 1.12's re-record.</summary>
        public const int Model127Layout = LogFormat.Model127StepSize;
        public const ulong Model127PoweredHash = 0xC8767BE318735761UL, Model127RainPoweredHash = 0xEDC9F3BB5E359EF0UL,
            Model127StormPoweredHash = 0x5E2F03AB78823CD0UL, Model127ContactHash = 0x2D0C399692C49F67UL, Model127RangeHash = 0x78DE68D8F22BF714UL,
            Model127TetherHash = 0x55BD49DE32723A61UL, Model127TumbleHash = 0x2CCA36CE669FB2E4UL;

        /// <summary>The record with the ESCs' clocks (format 78, w27-pilot-flight 1.9e, model 129): the first a golden flies over on them, whatever a
        /// later format adds.</summary>
        public const int EscClockLayout = 3936;

        /// <summary>
        /// The powered, rain and storm goldens begin flying (w27-pilot-flight 1.10, model 130, on 129: no law of a flight moves and
        /// no record; the model is what makes a build without the header's entry 55 refuse such a log): PoweredSetup's
        /// FlightSetup.StartFlying at the stick the script then holds, where models to 129 began at rest 300 m up and armed in free
        /// fall. From rest (FlyPowered's flying false: Model127Start, PoweredStickFromRest) each over the record with the ESCs'
        /// clocks is model 129's own run, every record and event: its pins here are the line's at c8f88a91
        /// (GoldenFlightTests.OnModel127sEscEachGoldenIsModel127s' print there). GoldenFlightTests.FromRestEachPoweredGoldenIsModel129s;
        /// the current pins stay held for w26-contact-step 1.12's re-record. Audited case by case on model 129, the start the whole
        /// move, each from its first step (from rest in brackets; the first 2 s are the script's before its first manoeuvre):
        /// - powered (0x525B96FFD803DEB8): never under its 300 m in the first 2 s and tilted 3.4° at most by the Windy field (290.4 m
        ///   and 25.1°: the fall until the rotors idled, nothing holding the attitude); ends at (51.6, 190.7, 55.9) m ((60.4, 178.6, 60.5)).
        /// - rain (0xA647CDB6F76BEBEA): never under 300 m, 1.2° at most (289.6 m, 3.8°); ends at (85.2, 190.3, 57.8) m ((89.2, 155.7, 57.8)).
        /// - storm (0x69A71493F5A1BDC3): never under 300 m, 4.5° at most (289.0 m, 62.8°); ends at (34.8, 194.6, 96.1) m ((36.2, 107.6, 53.0)).
        /// On model 127's ESC over its record the same three begun flying are 0x7913C5E4AD349AEB, 0x5628C90D4A5531BB and
        /// 0xE2D22EF6AB3F1998 (Model127Flying…): the clock moves them from the script's chop 6 s in, by 0.12, 0.10 and 0.04 m at
        /// most (GoldenFlightTests.BegunFlyingOnModel127sEscEachPoweredGoldenIsTheStartsOwn).
        /// Re-pinned once before 130 landed, when the rotors' stationary solve was made to return its root (the second review of
        /// PR #442): the start's last bits. They were 0x4FD4C79E9C0DA5FB, 0xC19B1EB3F9E2476E and 0xD2A941DA1001187B on the clock
        /// and 0x1CE4C437F6D1237A, 0x0E0042E5D0D8F7BB and 0xDD374FA2C0B2165D on model 127's ESC, and each flight reads the same
        /// to every printed digit (its first 2 s, its end to the centimetre, where the clock parts it); from rest nothing moved.
        /// Each is armed and uncrashed at its end, both ways. The contact, range and tether goldens begin on the ground and the
        /// tumble flies no rotor: none has a start to move.
        /// </summary>
        public const ulong Model129PoweredHash = 0xB34D8AC0BA709958UL, Model129RainPoweredHash = 0xDDF8851A259FC4BBUL,
            Model129StormPoweredHash = 0xCF43B3A8FA22C007UL;
        public const ulong Model127FlyingPoweredHash = 0x7913C5E4AD349AEBUL, Model127FlyingRainPoweredHash = 0x5628C90D4A5531BBUL,
            Model127FlyingStormPoweredHash = 0xE2D22EF6AB3F1998UL;

        /// <summary>The record with the rotors' grooves (format 79, w27-pilot-flight 1.6d, model 131): the first a golden flies over with the
        /// groove, whatever a later format adds. Without it (Model130Carve: ContactSpec.Groove off), over EscClockLayout, each golden keeps
        /// model 130's bits, every record and event: its pins are the line's own at c98d54f8, from a build of that commit (a temporary
        /// probe there), the powered three begun flying; from rest they are Model129PoweredHash's three. GoldenFlightTests.
        /// WithoutTheGrooveEachGoldenIsModel130s; the current pins stay held for w26-contact-step 1.12's re-record.</summary>
        public const int GrooveLayout = 4000;
        public const ulong Model130PoweredHash = 0x525B96FFD803DEB8UL, Model130RainPoweredHash = 0xA647CDB6F76BEBEAUL, Model130StormPoweredHash = 0x69A71493F5A1BDC3UL,
            Model130ContactHash = 0x5E0A5585F6E7E249UL, Model130RangeHash = 0xAE6B5E2350E7DF17UL, Model130TetherHash = 0x44775B65CCD064C3UL, Model130TumbleHash = 0xE7B7D9EF96AE0464UL;

        /// <summary>The line's goldens before the measured blade (w27-pilot-flight 1.9h-1), over the whole 4000-byte record: with model 126's blade
        /// (WithModel126sBlade) each is the line's own run (`fb --golden` on the line, whose current pins stay held for w26-contact-step 1.12's
        /// re-record; the storm's and the tumble's by the same flights), every record and event. GoldenFlightTests.WithModel126sBladeEachGoldenIsTheLines.
        /// Audited case by case with drone.json's blade, the sheet the whole move: the thrust and the torque are the props' tables', so what moves is
        /// the flapping's hub moments (by hand on the powered golden's first step the tilt away from the wind × 1.28, the roll × 1.03), the thrust an
        /// edgewise flow adds (6.8 % for 6.0 % in 6.5 m/s across the disc) and, with the factory's pitch draws, the blades' shares:
        /// - powered (0x059A54E2D489C89A), rain (0x5DA3FC002109013E), storm (0x7FB72F61DEF5D46C): from the first step, in proportion to their wind: at
        ///   2 s 0.25, 0.08 and 0.42 m and 0.5, 0.2 and 0.9° apart, at the same duty and within 14 rpm; they climb 0.06, 0.01 and 0.12 m/s faster, and
        ///   end 4.1, 4.1 and 5.0 m apart, 2.9, 2.9 and 2.6 m higher.
        /// - contact (0x205D002A75B18139), range (0x033025A2D7FCF2C0), tether (0xE6C778E4F819BBDE): from step 108, when the rotors first turn; at most
        ///   1.4 mm and 0.02° apart in the first 2 s, 16, 2 and 16 mm and 0.7, 0.1 and 0.7° in all, the same rest; the tether's line lies 6.46 m paid out for 6.95, one step of it past its solves.
        /// - the tumble flies no rotor and keeps its run.</summary>
        public const ulong Model137PoweredHash = 0xF297E698E9EA0EB8UL, Model137RainPoweredHash = 0x02582DDCC196CAEAUL,
            Model137StormPoweredHash = 0x801DB53D19CD50C3UL, Model137ContactHash = 0x781C815DA55CE749UL, Model137RangeHash = 0x469DBCDE2569C317UL,
            Model137TetherHash = 0x36A44E35817A99C3UL, Model137TumbleHash = 0xAB0D6A6C3F80F064UL;

        /// <summary>The line's goldens before the ESC's start from before Bluejay 0.21 (w27-pilot-flight 1.10f, D-195), over the whole 4000-byte
        /// record: with Bluejay 0.21's start (WithBluejay021, whose note is the audit case by case) each is the line's own run (`fb --golden` on
        /// the line at 57664a94, whose current pins stay held for w26-contact-step 1.12's re-record; the storm's by the same flight), every
        /// record and event. GoldenFlightTests.WithBluejay021sStartEachGoldenIsTheLines.</summary>
        public const ulong Model138PoweredHash = 0x059A54E2D489C89AUL, Model138RainPoweredHash = 0x5DA3FC002109013EUL,
            Model138StormPoweredHash = 0x7FB72F61DEF5D46CUL, Model138ContactHash = 0x205D002A75B18139UL, Model138RangeHash = 0x033025A2D7FCF2C0UL,
            Model138TetherHash = 0xE6C778E4F819BBDEUL, Model138TumbleHash = 0xAB0D6A6C3F80F064UL;

        public const ulong Model112PoweredHash = 0x384EF46138EBA04EUL, Model112RainPoweredHash = 0x6063CC9D0647DA5EUL,
            Model112StormPoweredHash = 0x56962F880F926790UL, Model112ContactHash = 0x48AF833293F4BDDEUL, Model112RangeHash = 0x8D0D6E817EA1CE40UL,
            Model112TumbleHash = 0x735EF99CDBB3989EUL, Model112TetherHash = 0x8B0F57422A8AC0E1UL;

        public const ulong Model74TetherHash = 0x3911B157986C67C6UL;

        /// <summary>The tether golden of model 77's merge (74 onto 73, before 77's chain), which the flight with the known-wrong linear
        /// step keeps (FlightSetup.TetherLinearStep: GoldenFlightTests.WithTheLinearStepTheTetherGoldenIsTheMerges).</summary>
        public const ulong Model77MergeTetherHash = 0x54648DC48823F74EUL;

        /// <summary>The physics integration 2 with the fiber's Newton step and its cut criteria (model 78, 77 merged onto 75), its audits.
        /// Model 75's tether golden, which the flight with the known-wrong linear step on model 70's drone.json (Model70Drone) with
        /// model 70's exit, lip and peel (Model70Tether) keeps over the whole record, every record and event: GoldenFlightTests.
        /// WithTheLinearStepAndTheOldExitTheTetherGoldenIsModel75s (75's other goldens are this model's own pins). Model 77's tether
        /// golden, which the flight with the clean sensors over model 73's 3360 bytes (77's record) and the Newton step keeps, every
        /// record and event (77's other goldens are model 73's pins): GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel77s.
        /// Model 75's tether pin is declared with its other pins (above, the climb's audit).</summary>
        public const ulong Model77TetherHash = 0xE8890ECCC20EAB59UL;

        /// <summary>The physics integration 2 with the climb's edgewise thrust and the fiber's Newton step (model 79, 76 merged onto
        /// 78), its audits. Model 78's tether golden, which the flight without the edgewise flow's thrust and torque
        /// (RotorFlappingSpec.EdgewiseThrust off) keeps over the whole record, every record and event (78's other goldens are model
        /// 75's pins): GoldenFlightTests.WithoutTheEdgewiseThrustEachGoldenIsModel78s. Model 76's tether golden, which the flight with
        /// the known-wrong linear step on model 70's drone.json (Model70Drone) with model 70's exit, lip and peel (Model70Tether)
        /// keeps, every record and event (76's other goldens are this model's own pins):
        /// GoldenFlightTests.WithTheLinearStepAndTheOldExitEachGoldenIsModel76s.</summary>
        public const ulong Model76TetherHash = 0x7122003D41C5E7BCUL, Model78TetherHash = 0x986F2B87C9E6E17DUL;

        /// <summary>A flight's contacts without the motors' heat and dirt (p7f-damage 1.6b's audit and known-wrong): motors that never heat
        /// nor foul, as at model 68.</summary>
        public static void WithoutTheHeat(FlightSetup s)
        {
            if (s.Contacts == null) return;
            s.Contacts = s.Contacts.Clone();
            s.Contacts.MotorHeat = false;
        }

        // The motors' heat (p7f-damage 1.6b) in a golden flight: heat, or by default on for a hash over the whole record and off over a
        // parent's layout (Model68Layout or shorter), whose pins predate it.
        static void Heat(FlightSetup s, bool? heat, int layout)
        {
            if (!(heat ?? layout > Model68Layout)) WithoutTheHeat(s);
        }

        /// <summary>A flight's contacts without the blade root rule (model 64's fix, ContactSpec.BladeRoot): a blade passes at any
        /// radius, as at model 63.</summary>
        public static void WithoutTheBladeRoot(FlightSetup s)
        {
            if (s.Contacts != null) s.Contacts.BladeRoot = false;
        }

        /// <summary>A flight's contacts without the shafts and the bearings (p7f-damage 1.6's audit and known-wrong): a rigid shaft on
        /// rigid bearings, as at model 63.</summary>
        public static void WithoutTheShafts(FlightSetup s)
        {
            if (s.Contacts != null) s.Contacts.MotorShaft = false;
        }

        /// <summary>A flight's contacts without the motors' bells (p7f-damage 1.5's audit and known-wrong): the can a rigid part, as
        /// at model 57.</summary>
        public static void WithoutTheBells(FlightSetup s)
        {
            if (s.Contacts != null) s.Contacts.MotorBell = false;
        }
        public const ulong Model50PoweredHash = 0x32CFEE62D75ECC24UL, Model50RainPoweredHash = 0x19A2E68386BF1DA9UL,
            Model50ContactHash = 0xE4B8CB8346751E29UL, Model50RangeHash = 0xBADF8E0897A61D92UL, Model50TetherHash = 0x316A98D76AD4F03FUL,
            Model50TumbleHash = 0xE798498661DECB53UL;

        /// <summary>A flight's contacts without the props at rest (p7f-damage 1.3b's audit and known-wrong): a resting prop passes
        /// through what it meets, as at model 50.</summary>
        public static void WithoutTheRest(FlightSetup s) => s.Contacts.BladeRest = false;

        /// <summary>A flight's contacts without the lever (p7g-legs 1.4's audit and known-wrong): 1.3's linear softening, k_t·(1 −
        /// P/P_sway) on the step before's axial load, never below 0. Since model 54 without the skid's frame too (WithoutTheFrame):
        /// the legs before the lever had none, so the audits that fly it are the older models' legs.</summary>
        public static readonly Action<FlightSetup> WithoutTheLever = s =>
        {
            if (s.Contacts == null) return;
            s.Contacts = WithoutTheFrameContacts(s.Contacts);
            s.Contacts.LegLeverLength = 0;
        };

        /// <summary>A flight's contacts as model 50's legs (the hanging half and the stub's audit and known-wrong, model 51): a
        /// hanging half turned by its cantilever's share alone (ContactSpec.HangingGive off), and a broken leg's stub on the free
        /// tube's spring (LegDamageSpec.StubStiffness 0). Every golden flies with it as with the fix: none parts a leg.</summary>
        public static readonly Action<FlightSetup> WithoutTheHangingGive = s =>
        {
            if (s.Contacts == null) return;
            s.Contacts = s.Contacts.Clone();
            s.Contacts.HangingGive = false;
            if (s.Contacts.Legs != null) s.Contacts.Legs.StubStiffness = s.Contacts.Legs.StubStiffnessUp = 0;
        };

        /// <summary>A flight without the anchors' reach (w9-village-physics 2.4, model 86's known-wrong): a sliding anchor's
        /// stretch unbounded (ContactSpec.AnchorReach off on the model's own copy), model 85's slide. An older model's kept audit
        /// flies with it; a flight to be recorded sets it on its setup's ContactSpec instead, which the header records (2.9).</summary>
        public static readonly Action<FlightCore> WithoutTheReach = core => core.Contacts.Spec.AnchorReach = false;

        /// <summary>Physics_materials.json's rows without their crown blocks (w9-village-physics 2.3's known-wrong, model 89's twig
        /// shells: 30 N/m a part with no limit, the blades glancing; a copy, the hash the file's). An older model's kept audit flies
        /// through a crown with it.</summary>
        public static MaterialRow[] WithoutTheCrowns(MaterialRow[] rows)
        {
            var copy = (MaterialRow[])rows.Clone();
            for (int i = 0; i < copy.Length; i++) copy[i].Crown = null;
            return copy;
        }

        /// <summary>A flight's contacts without the skid's frame (p7g-legs, model 54's audit and known-wrong): one value both ways,
        /// every leg the cantilever along the skid as across it (ContactSpec's frame give, sway load and lever 0, LegDamageSpec's
        /// frame shares 0), model 51's legs.</summary>
        public static readonly Action<FlightSetup> WithoutTheFrame = s =>
        {
            if (s.Contacts == null) return;
            s.Contacts = WithoutTheFrameContacts(s.Contacts);
        };

        public static ContactSpec WithoutTheFrameContacts(ContactSpec c)
        {
            c = c.Clone();
            c.LegFrameSideStiffness = c.LegFrameSwayLoad = c.LegFrameLeverLength = 0;
            if (c.Legs != null) c.Legs.FrameTopShare = c.Legs.FrameJointShare = c.Legs.FrameSelfStiffness = 0;
            return c;
        }

        /// <summary>Its audit against p7g-legs (GoldenFlightTests.WithoutTheLineEachGoldenIsModel41s): p7g-legs' model 41 record is
        /// the record less the fiber's 104 and the blade strikes' 384 bytes at Model28Layout (Model41Skip), and its pins, which
        /// every golden flown without the line's mechanisms (no surfaces.json, no area laws, no line, no props.blade, model 34's
        /// yaw I) keeps bit for bit, every record and event.</summary>
        public const int Model41Skip = LogFormat.Model44StepSize - LogFormat.Model28StepSize;
        public const ulong Model41PoweredHash = 0xCA9A9F3EF97C2118UL, Model41RainPoweredHash = 0x724D775C852F6B48UL,
            Model41ContactHash = 0xB7391628EDE527ADUL, Model41TumbleHash = 0xA6914F6702FE98F3UL, Model41RangeHash = 0x1FB746560EDFD45AUL;

        /// <summary>w9-village-physics 2.6: the same audit's contact flight on the law's section yield. Model 41's leg_fr bowed at the
        /// 2.6 m/s corner touch past its edge's first yield and kept a 0.065° set there; since 2.6 the set starts at the section's
        /// own yield (2.94–3.28 N·m on these draws) and the edge's local yield only cracks it (every leg Cracked, no set). The
        /// model-63 fixture keeps its crack factor 0.5, so the set's onset is the whole move. Audited (design.md 2.6 §5).</summary>
        public const ulong Model41ContactOnTheSectionsYieldHash = 0xE8FBF706509DA086UL;

        /// <summary>Its audit against p7f-damage (GoldenFlightTests.WithoutTheLineEachGoldenIsModel35s): p7f-damage's model 35
        /// record is the record less the fiber's 104 bytes at Model28Layout (Model35Skip), and its pins, which every golden flown
        /// without the line's mechanisms (no surfaces.json, no area laws, no line, model 34's yaw I) keeps bit for bit, every
        /// record and event, the fiber's block zero on every record.</summary>
        public const int Model35Skip = LogFormat.Model38StepSize - LogFormat.Model28StepSize;
        public const ulong Model35PoweredHash = 0xC1053CA7562E61ACUL, Model35RainPoweredHash = 0xA6DB29F570B76DF7UL,
            Model35ContactHash = 0x6A44DA1874A49725UL, Model35RangeHash = 0x00CBE79581238DE7UL, Model35TumbleHash = 0x9931AD0B7F279044UL;

        /// <summary>The integration's audit against p7b-airframe--micro (GoldenFlightTests.WithoutTheInterferenceTheGoldenFlightsAreTheMicroBranchs):
        /// that branch's model 23 pins over its 1840-byte record (model 19's 1808 bytes, then the own wake's 32), which each golden
        /// flown without the interference keeps bit for bit. Since model 25 the contact flight's is with 1.6c's stick spring
        /// (0xDFC291AE4872A3B7); the branch's own 0xFF836F92A12B4AB0 holds with the stick anchor at the contact point (a
        /// temporary edit, reverted; ContactHash's notes).</summary>
        public const ulong MicroPoweredHash = 0x5073BC74B404B3AAUL, MicroContactHash = 0xDFC291AE4872A3B7UL, MicroRainHash = 0x789866FBE53F0C70UL,
            MicroTumbleHash = 0xDB5DEEA6285B6184UL;

        // 1.6: first recorded with ModelVersion 4 as 0x8B568804552379E6.
        // 1.6 and 1.4b merged: re-recorded with ModelVersion 5. Audited against 1.6: with every filter off and the PID
        // reading the gyro at the loop (the temporary edit), hashed over 1.6's 1112 bytes with its events, the flight is
        // 1.6's 0x8B568804552379E6 bit for bit. With the builder's chain the controller's state moves from step 2 (D min's
        // filters, disarmed) and the motion from the first armed step, 9; the flight keeps its course: the sticks held at
        // the same step (7219) and the skids down at the same step (7412), off the ground 1 ms later, 140.1 mm up in the
        // held bounce against 142.3, the last hop after the cut ending 8 ms later (step 9313 against 9305), 5 impacts,
        // the same height at rest. It has no audit against 1.4b, whose core has no contacts: the flight starts on the floor.
        // Model 5: 0xF1D0832353311083.
        // 1.7: re-recorded with ModelVersion 6, audited: with the midpoint passes at 0 (the temporary edit) the flight is
        // model 5's 0xF1D0832353311083 bit for bit. With them it moves from step 1, by at most 1.0 µm and 0.62 µrad, and
        // keeps its course: the sticks held at step 7219, 5 impacts, at rest at the same height to 10 µm on 8 pairs.
        // Model 6: 0x3EE12C8D692BADF3.
        // p7b-airframe 1.0: re-recorded with ModelVersion 7 (τ_esc 0.4 ms), audited: with τ_esc at 5 ms the flight is model
        // 6's 0x3EE12C8D692BADF3 bit for bit. At 0.4 ms it keeps its course: the sticks held at step 7220 (7219), the skids
        // down at the same step (7412), the held bounce 135.7 mm up (140.1), the last touchdown after the cut 16 ms
        // earlier (step 9297 against 9313), 5 impacts, no crash, at rest at the same height to 1.5 µm.
        // Model 7: 0x3AF33645FF8F1919.
        // p7b-airframe 1.1: re-recorded with ModelVersion 8 with the motors' asymmetry on (seed 0x450F's draws, as the
        // powered flight's), audited: with it off, over model 7's layout, model 7's flight bit for bit (the kept test). With
        // it the flight moves from the first armed step, 9, and keeps its course: 5 impacts, no crash, at rest on 8 pairs
        // 4 µm from the identical-rotor flight's height, the idling props' unbalance shaking it at 0.11 mrad/s.
        // Model 8: 0x5D45B356ECD6B940.
        // p7b-airframe 1.2: re-recorded with ModelVersion 9 with the rings on, audited: with them off, over model 8's layout,
        // model 8's flight bit for bit (the kept test). With them it is model 8's to step 8709: in the held bounce's last
        // drop (1.0 m/s down, 72 mm above its standing height, on the held throttle) the front right rotor reaches η 0.45
        // (v_h 1.9 m/s), the others within 8 steps; all four leave below η 0.2 as the skids land (steps 8776–8778), the front
        // right once more on the last hop (8952–8973). It keeps its course: 5 impacts, no crash, at rest 0.2 mm and 0.19 mrad
        // from model 8's; 133 events against 123.
        // Model 9: 0x8D965FFD8708C6C3.
        // p7b-airframe 1.3: re-recorded with ModelVersion 10 with the ground effect on, audited: with it off, over model 9's
        // layout, model 9's flight bit for bit (the kept test). With it the flight moves from step 10, the first with the
        // rotors turning: on its legs the hubs stand 0.288 m (2.27 R) above the floor, inside the cushion and the wash's 4 R.
        // It keeps its course: the climb 8 mm higher at 1 s on the cushion (0.740 m against 0.732), the same at 4 s; the
        // sticks held 7 ms later (the skids below 0.1 m at step 7079 against 7072), the held bounce 163.3 mm up against
        // 130.1 (the held throttle gains the cushion near the floor), at most 54 mm apart (step 8766) and 19 mrad, 5 impacts,
        // no crash, at rest at the same height to 10 µm and 15 mm aside; 135 events against 133.
        // Model 10: 0x05EDD1881425872E.
        // p7b-airframe 1.3c: re-recorded with ModelVersion 11 with the flapping on, audited: with it off, model 10's flight bit
        // for bit (the kept test). With it the flight moves from step 9, the first with the rotors turning in Calm's air, and
        // keeps its course: at most 15 mm from model 10's path, 5 impacts, no crash, at rest at the same 0.2519 m, 11 mm aside.
        // The tumble has no rotors and keeps model 10's hash.
        // Model 11: 0xF6E32F2FDC831268.
        // p7b-airframe 1.5: re-recorded with ModelVersion 12 on the P50B's table, audited as the powered flight: on model 11's
        // table it is model 11's bit for bit. It keeps its course: 5 impacts, no crash, at rest on 8 contacts at the same
        // 0.2519 m, 0.53 mm aside, the packs 2 mV apart. The tumble has no rotors and keeps model 10's hash.
        // Model 12: 0x8B50CC1BD8EBC8FF. p7b-airframe 1.4: re-recorded with ModelVersion 13, the modes in its setup, audited as the
        // powered flight: with them off, over model 12's layout, it is model 12's bit for bit. With them it moves from step 9
        // and keeps its course: within 32 mm of model 12's path, 5 impacts, no crash, at rest at the same 0.2519 m, 26 mm aside.
        // Model 13: 0xD1EA300928A02EEE. D-050: re-recorded with ModelVersion 14, audited as the powered flight: with the sling
        // put back, model 13's file flies model 13's bit for bit; the strapped payload alone moves it from step 1 and it keeps
        // its course (within 35 mm, 5 impacts, at rest at the same 0.2519 m, 24 mm aside). On D-050's file (the legs 3.5 mm
        // further out, the T-joints on the ground) it moves from step 1 and keeps its course: within 40 mm of model 13's path
        // (step 2268) and 26 mrad, 5 impacts, no crash, at rest on 8 contacts at the same 0.2519 m, 35 mm aside; 129 events
        // against 153.
        // Model 14: 0xB57132DE1812820D. The electronics fit (ModelVersion 15), audited as the powered flight: on model 14's
        // fit it is model 14's bit for bit. On the fit it moves from step 1 and keeps its course: within 7.2 mm of model 14's
        // path (step 8816, the held bounce) and 4.3 mrad, 5 impacts, no crash, at rest on 8 contacts at the same 0.2519 m,
        // 5.7 mm aside; 131 events against 129.
        // Model 15 on unity/main: 0xC378E1EFFB9AEC93. On p7c-wind's branch, from model 5 (0xF1D0832353311083):
        // p7c-wind 1.4: re-recorded with ModelVersion 6 in the Calm field. Audited as the powered one: in still air
        // (StillAirContactHash) and in the steady 5 m/s (0x7F53C9713DCE5641) both models fly every record and event of
        // the 12 000 steps bit for bit over model 5's bytes. In Calm the flight moves from its first step (the field's
        // draws are new) and keeps its course: 5 impacts as model 5's, at rest 0.2519 m up on its 8 touching pairs.
        // p7c-wind 1.6: re-recorded with ModelVersion 7, audited as the powered one (model 6's drone flies model 6's pin).
        // With the new drag the flight moves from step 9, the first armed step's motion (position.x), and keeps its
        // course: 5 impacts as model 6's, at rest 0.2518 m up, 9.5 cm from model 6's resting place in Calm (1.8 mm in
        // still air); in a steady 5 m/s it drifts 0.8 m against 1.7 and touches down with 5 impacts against 7.
        // p7c-wind 1.5: re-recorded with ModelVersion 8, audited as the powered one (above); in Calm's band, 1.35 times
        // model 7's, the flight moves from step 1 and keeps its course: 5 impacts, at rest 0.2518 m up on 8 touching pairs.
        // p7c-wind 1.7: re-recorded with ModelVersion 9, audited as the powered one: over model 8's 1392 bytes it is
        // model 8's pin (Model8ContactHash) bit for bit; only the camera's air is new.
        // Model 10 on p7c-wind's branch: 0xBC4E9FA68E254625.
        // p7c-wind merged with unity/main: re-recorded with ModelVersion 17, audited as the powered flight (above), against
        // each parent bit for bit. In the Calm field on D-050's drone it moves from step 1 and keeps its course: 5 impacts,
        // no crash, at rest on 8 touching pairs at 0.2518 m, 50 mm from where it rose; 125 events.
        // Model 17: 0x4D5A4F57872D01F7. p7c-wind 1.5's re-grade (ModelVersion 18), audited as the powered flight. In Calm's
        // band, 1.32 times model 17's, it moves from step 1 and keeps its course: 5 impacts, no crash, at rest on 8 touching
        // pairs at 0.2518 m, 51 mm from where it rose; 125 events.
        // Model 18: 0x1152D64875230761. D-060 (ModelVersion 19), audited as the powered flight. It moves from step 1 (on its
        // legs the hubs, 0.288 m up, are now under d + z0 = 0.30 m, in the cover's still air) and keeps its course: within
        // 20 mm of model 18's path and 1.2 mrad, 5 impacts, no crash, at rest at the same 0.2518 m, 20 mm aside. To 0.5 m it
        // is the class-4 step's to step 290 (still air at the hubs on the floor) and moves from step 291, as they rise into
        // the field: within 2.7 mm and 1.3 mrad, 5 impacts, no crash, at rest at the same 0.2518 m, 0.8 mm aside.
        // Model 19: 0x8C1E6B066F143A67. p7b-airframe 1.3d (ModelVersion 21), audited as the powered flight: without the wake it
        // is model 19's pin; with it it moves from step 9, the first armed step, and keeps its course: Calm's hover skews the
        // wakes little (the largest interference 0.12 m/s), 5 impacts, no crash, at rest at the same 0.2518 m, 3 mm from model
        // 19's resting place.
        // Model 19 on p7b-airframe--micro: D-064, re-recorded with ModelVersion 23 with the rotors' own wakes and the motors'
        // new spreads, and the re-ingested wash on published numbers (Dekker et al. 2023's loop, Healy et al. 2021's level)
        // moving the torque too, 0xFF836F92A12B4AB0. Audited: with the wash's model 19 numbers and its torque at the freestream's
        // inflow (a temporary edit in Propulsion and GroundEffectSpec, reverted) and without the wakes and the spreads, over the
        // first 1808 bytes, every record and event is model 19's. Against that same flight on the new wash (D-064's sources off)
        // it moves from step 9, the first armed step, and keeps its course: 5 impacts, no crash, at rest at the same 0.2518 m,
        // 44 mm aside, the heading 0.15° apart.
        // Model 24: re-recorded with both, audited as the powered flight: without the interference the micro branch's
        // 0xFF836F92A12B4AB0 (the kept test); without D-064's sources under the temporary switches the rotor-wake branch's
        // 0x67D93616B88664A4, and with neither model 19's 0x8C1E6B066F143A67 (and, on main's drag in still air over main's
        // layout, model 15's 0x557DEBE410FAEEA1). It moves from step 10 against the first and step 9, the first armed step,
        // against the second, and keeps its course: 5 impacts, no crash, at rest at the same 0.2518 m on 8 pairs, 3.3 mm and
        // 25 mm from their resting places, within 0.16° and 1.5° (the held bounce); the largest interference 0.125 m/s.
        // Model 22 on p6-flight-core--landing: 0x8C1E6B066F143A67. 1.6c's stick spring on the slip (ModelVersion 23, D-067):
        // with the old anchor at the contact point (a temporary edit, reverted) it is model 22's pin bit for bit; with the new,
        // 0x5B8655B7F91E4D75: 5 impacts, no crash, at rest at the same 0.2518 m, 0.24 mm aside: on its skids nothing rolls,
        // so the bits move only by the rule's arithmetic.
        // Model 24: 0xA93D2534E875790F. The landing's merge (ModelVersion 25): re-recorded with 1.6c's stick spring under the
        // interference and D-064. Audited against each parent with the other side off (temporary edits, reverted): with the
        // stick anchor back at the contact point it is model 24's pin bit for bit; without the interference and D-064's
        // sources (the wash on model 19's numbers and its torque at the freestream's inflow), over the first 1808 bytes, the
        // landing branch's 0x5B8655B7F91E4D75; with neither model 22's 0x8C1E6B066F143A67, and on main's drag in still air
        // over main's layout the landing's 0x78A919AAD7858813 and, with the old anchor, model 15's 0x557DEBE410FAEEA1. It
        // moves from step 3 against model 24 (the skids stand on the floor from the first step: the rule's arithmetic) and
        // from step 9, the first armed step, against the landing's, and keeps its course: 5 impacts, no crash, at rest at the
        // same 0.2518 m on 8 pairs, 0.64 mm and 26.9 mm aside, within 0.66 mm and 0.013° of model 24's path and 31 mm and
        // 1.4° of the landing's (the held bounce).
        // Model 22 on p7b-airframe--power: 0x8C1E6B066F143A67. D-066 (ModelVersion 23), audited as the powered flight: it keeps its course, 5 impacts,
        // no crash, at rest on 8 contacts at 0.2519 m against 0.2518, 18 mm aside.
        // Model 25: 0x0F21FF2A28BA0E16. The power merge (ModelVersion 26): re-recorded with D-066's drone. Audited: on model
        // 22's drone it is model 25's pin bit for bit (the kept test); without the interference and D-064's sources, with the
        // wash on model 19's numbers, its torque at the freestream's inflow and the stick anchor at the contact point
        // (temporary edits, reverted), over 1808 bytes, the power branch's 0xAF0C71C9193B4326. It moves from step 1 against
        // model 25 (the lighter body) and from step 3 against the power branch's (1.6c's spring on the standing skids), and
        // keeps its course: 5 impacts, no crash, at rest at 0.2519 m on 8 pairs (0.2518 and 0.2519), 59 mm and 42 mm aside,
        // within 117 mm and 1.5° of model 25's path and 49 mm and 1.5° of the power branch's (the held bounce).
        // Model 18 on p7a-ground: 0x1152D64875230761. p7a-ground 1.10: re-recorded with ModelVersion 23, the floor's belt_bare now
        // surfaces.json's soil (the setup carries the table; the record's layout is model 18's). Audited: without the table
        // the flight is model 18's, every record and event (WithoutTheSoilTheContactGoldenIsModel18s, restated at model 27). With it the
        // flight moves from step 2, the first whose forces take the soil: the skids sink into belt_bare from the start.
        // It keeps its course: the same climb (0.7424 m at 1 s against 0.7420), the held bounce lower on the soil (its top
        // 0.4094 m against 0.4511), 3 impacts against 5, at most 53.8 mm from model 18's path, no crash, at rest on its
        // skids 3.9 mm deeper (0.2479 m against 0.2518; the half-skids 3.5–4.3 mm in, 5.3–5.6 mm at the deepest); 91
        // events against 125.
        // Model 26: 0xAAEA31DBFBB13710. The ground merge (ModelVersion 27): re-recorded with p7a-ground 1.10's soil under the
        // physics line's model 26 (the floor's belt_bare as surfaces.json's soil; D-066's drone, the interference, D-064 and
        // 1.6c's stick spring). Audited against each parent with the other side off: without surfaces.json it is model 26's
        // pin, every record and event (WithoutTheSoilTheContactGoldenIsModel26s, kept); on model 22's drone without the
        // interference and D-064's sources, over 1808 bytes, with the wash on model 19's numbers and its torque at the
        // freestream's inflow, the stick anchor at the contact point and D-060's field back at z0 0.03 m, σ_u/U 0.135 and the
        // 1 m cut (temporary edits, reverted), p7a-ground's model 23 pin 0xA248F9B82CF85639, and without the table model 18's
        // 0x1152D64875230761. It moves from step 2 against model 26 (the first whose forces take the soil) and from step 1
        // against p7a-ground's (the lighter body), and keeps its course: the climb as model 26's (0.8202 m at 1 s against
        // 0.8238), no crash; the first touchdown, at 1.55 m/s, sinks the deepest node 5.52 mm (p7a-ground's 5.69 at 1.71 m/s);
        // D-064's own wake gives the held bounce a fourth impact (4 against p7a-ground's 3; 5 on model 26's rigid floor), which
        // sets the skids down 24.6 mm from that touchdown, past half a groove's width, on fresh soil (p7a-ground's 5.2 mm,
        // inside its grooves; without the own wake 3 impacts and 7.4 mm), so it rests on its skids 2.0–2.3 mm in (the grooves
        // 2.8–3.3 mm at the deepest) at 0.2497 m against p7a-ground's 0.2479 and model 26's 0.2519, 28 mm from both; within
        // 47 mm and 1.5° of model 26's path and 105 mm and 1.2° of p7a-ground's (the held bounce); 92 events against 125 and 91.
        // Model 31 on p7d-tether (1.6; 0x89EEA4CA37C2ACD0): re-recorded on the 2008-byte record, the fiber's block zero; over model 28's 1904 bytes
        // it is model 28's pin, Model28ContactHash, bit for bit (the kept test).
        // Model 33 on p7a-ground: 0x37C4BFF09B9C22E2 (its model 27's, carried to 33: 1.13's pull acts only in rain and 1.12's
        // layers touch nothing on the floor).
        // The physics integration 2 (ModelVersion 34, p7c-wind 30, p7a-ground 33 and p7d-tether 31 merged onto 26): the ground's
        // soil on the line's 2008-byte record. Audited against each parent with the other side off (GoldenFlightTests' kept
        // audits): over model 28's 1904 bytes it is p7a-ground's model 33 pin, every record and event, the fiber's block zero on
        // every record (OverModel28sRecordEachGoldenIsModel33s); without surfaces.json it is p7d-tether's model 31 pin over the
        // whole record (WithoutTheGroundTheGoldenFlightsAreModel31s) and model 26's over 1904 bytes
        // (WithoutTheSoilTheContactGoldenIsModel26s). The floor has no cut, and its Calm field calls no Atan2. So it is model
        // 33's flight step for step; against p7d-tether's it moves from step 2 (the soil), 4 impacts against 5, at rest at
        // 0.2497 m against 0.2519, 28 mm aside, within 47 mm and 1.5 deg of its path; 92 events against 125.
        // Model 34: 0xE4C64497E36A0322. Betaflight's yaw I (ModelVersion 36), audited as the powered flight: on model 34's yaw I
        // it is model 34's pin, every record and event (the kept test), and every older kept audit holds on it. It moves from
        // step 10, the first with the rotors turning, and keeps its course: within 0.5 mm and 0.07° of model 34's path, 4
        // impacts as model 34's, at rest at the same 0.2497 m on 4 pairs, 0.2 mm aside.
        // On p7f-damage (off model 26), model 26: 0xAAEA31DBFBB13710. p7f-damage 1.2 (ModelVersion 29), audited as the powered flight (model 26's pin under the
        // kept test's switches). It moves from step 9, the first armed step, under either share: the inertia alone
        // (0x448A9D8E4A535411; Calm's hover has little edgewise flow) by at most 1.0 mm and 0.06°; the pitch alone
        // (0xD7986813EEECBEA6) by 17.2 mm and 0.86° (step 9467, the held bounce); both by 18.0 mm and 0.86°. It keeps its course: 5
        // impacts, no crash, at rest at the same 0.2519 m on 8 pairs, 17.6 mm from model 26's resting place.
        // Model 29: 0xFC78C0BDDEFA2725. p7f-damage 1.3 (ModelVersion 35): re-recorded on the 2288-byte record, its blade strikes' 384
        // bytes zero: no disc cuts anything on the floor (0 passes), so over model 29's 1904 bytes it is model 29's pin, every record
        // and event (the kept test, OverModel29sLayoutEachGoldenIsModel29s), the strikes on or off; 5 impacts, no crash, at rest
        // 0.2519 m up on 8 pairs, as model 29.
        // Model 38: 0xEA8C1FA9BBE6A19E (the line), model 35: 0x6A44DA1874A49725 (p7f-damage). The physics integration 2 with
        // p7f-damage (ModelVersion 40): p7f's blades on the floor's belt_bare soil. Audited against each parent with the other
        // side off (both kept tests): without props.blade, over 2008 bytes, model 38's pin, every record and event, the
        // strikes' block zero; without surfaces.json on model 34's yaw I, over p7f's record, model 35's, the fiber's block
        // zero. No disc cuts the floor or its soil (0 passes; the strikes off give the same bits). It moves from step 9, the
        // first armed step, against the line's (the blades' pitch draws: the inertia alone leaves it 1.6 mm from it) and keeps
        // its course: within 12.4 mm and 0.77° of the line's path, 4 impacts as the line's, at rest at the same 0.2497 m on 4
        // pairs, 9.6 mm aside. Against p7f's it moves from step 2 (the soil; the yaw I alone leaves it 0.1 mm apart): within
        // 47.1 mm and 1.9° of its path, 4 impacts against 5, at rest at 0.2497 m against 0.2519, 36.8 mm aside.
        // On p7g-legs (off model 26), model 26: 0xAAEA31DBFBB13710. p7g-legs 1.1 (ModelVersion 37): re-recorded with the plastic legs. Audited: on model
        // 26's legs it is model 26's pin bit for bit (the kept test). It moves from step 1 (the lighter body on the derived
        // 52.3 kN/m spring and its 103 N·s/m damper, the skids standing on the floor from the first step) and keeps its
        // course: 6 impacts against 5, no crash, at rest at 0.2528 m against 0.2519 (the stiffer
        // spring sinks 0.24 mm under a leg's share, the assumed 10 kN/m 1.24 mm), 74 mm aside, within 80 mm and 1.8° of model
        // 26's path (the held bounce).
        // Model 37: 0xA3B92A5D52CFE546. p7g-legs 1.2 (ModelVersion 39): re-recorded with the legs' side give and their failure
        // law. Audited: without them (WithModel37Legs), over 1904 bytes, it is model 37's pin bit for bit (the kept test). With
        // them it moves from step 3 (the skids standing on the floor: their springs across the legs, 262 N/m with the anchor in
        // series, from the first steps) and keeps its course: 8 impacts (6), no crash, at rest at the same 0.2528 m on 8 pairs,
        // 163.6 mm from model 37's resting place, within 165 mm and 6.5° of its path (the held bounce, where the soft legs sway
        // at the tube's own ζ 0.015). The held bounce comes down spinning at 4.3 rad/s about z, so leg_fr's corner touches at 2.6
        // m/s and its tube bows past the buckling load: it cracks and keeps a set of 0.065° (1.90 N·m past 1.69, step 8916); the
        // other three stay intact. On the legs' assumed ζ 0.2 carried across (a temporary edit) the side damper alone cracked all
        // four at that touch.
        // Model 39: 0xFCA3F1141457625C. p7g-legs 1.3 (ModelVersion 41): re-recorded with a damaged leg changing the drone and the
        // side give's parts (the tube's give less P·Δ, the jaws held by their friction, the crack flown). Audited: model 37's pin
        // without the legs' law over 1904 bytes (the kept test, as before). It moves from step 3 (the skids standing: the side
        // give 265 N/m with the jaws held against 1.2's 260 with their bed) and keeps its course: 8 impacts (8), no crash, at
        // rest at the same 0.2528 m on 8 pairs, 169.8 mm from model 37's resting place (39: 163.6) and 1.06° from its attitude.
        // The held bounce's spinning 2.6 m/s corner touch now loads every leg past its sway load, and P·δ at the clamps cracks
        // all four with sets of 0.039°, 0.121°, 0.003° and 0.002° (39: leg_fr alone, 0.065°); none parts, so no piece drops.
        // Model 44: 0xC3FBF4393BE70692 (the line), model 41: 0xB7391628EDE527AD (p7g-legs). The physics integration 2 with
        // p7g-legs (ModelVersion 46): p7g's PVC-U legs, their side give and their law on the floor's belt_bare soil (the soil's
        // leg coupling, ContactModel.SoilTrial). Audited against each parent with the other side off (both kept tests): on
        // model 26's legs, over 2392 bytes, model 44's pin, every record and event; without surfaces.json, props.blade and the
        // line's yaw I, over p7g's record, model 41's. Its shares (the switches): on p7g's legs without their side give and law
        // (WithModel37Legs) it leaves the line's flight from step 1 (the lighter body on the stiffer spring); the side give moves
        // it from step 3 (the skids standing in the soil: the groove's anchor in series with the tube's give), by at most 98.5 mm
        // and 1.82°; with the law off (Legs null) every byte of the line's 2392 is the same (no leg passes a capacity), and so
        // with the strikes off (no disc cuts the floor). It keeps its course: 3 impacts against the line's 4, no crash, at rest at
        // 0.2494 m against 0.2497 on 4 pairs (the soil's half-skids), 79.7 mm from the line's resting place and within 97.1 mm
        // and 1.66° of its path, the deepest nodes 2.9–5.7 mm into the soil, the side give at rest 201 N/m; against p7g's (8
        // impacts on the rigid floor, its spinning corner touch cracking all four) 11.8 mm from its rest. Every leg intact.
        // Model 46: 0x1AAB934D74816482. p7g-legs 1.4 (ModelVersion 49): re-recorded with the leg across its tube as a lever on the 2816-byte
        // record. Audited: with the lever off (WithoutTheLever, 1.3's softening) model 46's pin over its 2784 bytes, every record and event,
        // the lean zero (the kept test WithoutTheLeverEachGoldenIsModel48s). With it, it moves from step 3 (the standing skids' points on
        // their levers) and keeps its course: within 1.9 mm and 0.85° of model 46's path, 3 impacts as 46's, at rest 0.2495 m up against
        // 0.2494 on 4 pairs, 1.2 mm from 46's rest; the largest lean 9.6 mm; every leg intact.
        // Model 50 (the legs' lever on the line) keeps it: no line and no disc in the soil (0 blade passes; the tip slide off, the
        // same bits), and with the lever off it is model 48's, which kept model 46's (WithoutTheLeverEachGoldenIsModel48s).
        // Model 50: 0xE4B8CB8346751E29. p7f-damage 1.3b (ModelVersion 52): re-recorded on the 2944-byte record (the resting blades' block
        // after model 50's 2816 bytes). Audited: over its first 2816 bytes model 50's pin, every record and event, with the props at
        // rest on and off, the block zero on every record (GoldenFlightTests.WithoutARestingPropEachGoldenIsModel50s): no prop rests
        // on anything in it.
        // The skid's frame fore and aft (ModelVersion 54, off model 51's 0xE4B8CB8346751E29, on the 2816-byte record): re-recorded as
        // 0xB40293EBA12A4258 (Model54ContactHash) with each leg the skid's frame
        // along the skid (784 N/m at the foot against the cantilever's 268). Audited: without the frame (WithoutTheFrame, one value
        // both ways) model 51's pin, every record and event (model 54's WithoutTheFrameEachGoldenIsModel51s; since 60 WithoutTheHangingGiveEachGoldenIsModel50s). With it, it moves
        // from step 3 (the standing skids' points along the skid on the frame's give) and keeps its course: within 17.7 mm and
        // 0.57° of model 51's path, 3 impacts as 51's, at rest 0.2494 m up against 0.2495 on 4 pairs, 13.9 mm from 51's rest; the
        // largest lean 8.3 mm; every leg intact.
        // Model 59: 0x23F1CAAA06836829 (the props at rest's 52, kept through 55, 57 and 59: no line, no prop at rest). The physics
        // integration 2 with the skid's frame (ModelVersion 60, 54 merged onto 59): re-recorded. Audited case by case: without the frame
        // (WithoutTheFrame) it is model 59's pin over the whole record, every record and event (GoldenFlightTests.
        // WithoutTheFrameEachGoldenIsModel59s, kept; flightbench's line), and over model 50's 2816 bytes with the props at rest on
        // and off it is the frame's model 54 pin, every record and event, the resting blades' block zero (WithoutTheCutsTheRestAnd
        // TheFiberContactsEachGoldenIsModel54s, kept). With the frame it is 54's flight (no line, no prop at rest): from step 3,
        // within 17.70 mm and 0.567° of model 59's path, 3 impacts as 59's, 65 events against 71, at rest 0.2494 m up against
        // 0.2495 on 4 pairs, 13.85 mm from 59's rest; the largest lean 8.26 mm (9.56); every leg intact.
        // Model 58 (p7f-damage 1.5, the motors' bells): re-recorded on the 3040-byte record (the bells' block after 2944). Audited
        // case by case: over its first 2944 bytes model 57's pin (Model57ContactHash), every record and event, with the bells on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel57s): no motor's band touches anything in it.
        // Model 63 (the physics integration 2 with the bells, 58 merged onto 60): re-recorded on the 3040-byte record, 60's flight
        // and the bells' zero block. Audited case by case: over model 57's 2944 bytes model 60's pin (Model60ContactHash), every record
        // and event, with the bells on and off, the block zero on every record (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel60s):
        // no motor's band touches anything in it; without the skid's frame model 58's pin (Model58ContactHash) over the whole record
        // (WithoutTheFrameAndTheCutsEachGoldenIsModel58s).
        // Model 64 (the body over the fountain and D01's canister): re-recorded. Audited case by case: on model 63's drone.json (the
        // old coil, Model63Drone; the line out of the old rear cap, Model63Tether) with the fountain through the body it is model
        // 63's pin (Model63ContactHash), every record and event (GoldenFlightTests.OnTheOldCoilEachGoldenIsModel63s, flightbench
        // --golden), so the canister is the whole move. It leaves 63's path at step 2 and keeps its course: 3 impacts as 63's, at rest 0.2495 m up against 0.2494 on 4 pairs,
        // 10.7 mm and 0.29° from 63's rest.
        // Model 66 (p7f-damage 1.6, the shafts and the bearings): re-recorded on the 3168-byte record (the shafts' block after 3040).
        // Audited case by case: over its first 3040 bytes model 63's pin (Model63ContactHash), every record and event, with the shafts on and
        // off, the block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel63s): no shaft passes its yield and
        // no bearing its static rating in it.
        // Model 68 (the physics integration 2 with the shafts, 66 merged onto 65): re-recorded on the 3168-byte record. Audited case
        // by case: over its first 3040 bytes model 65's pin (Model65ContactHash), every record and event, with the shafts on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel65s): no shaft passes its yield and no bearing
        // its static rating on the canister either; on model 63's drone through the body, with the 0-force hold and no blade root, model
        // 66's pin over the whole record (OnModel63sDroneEachGoldenIsModel66s).
        // Model 70 (p7f-damage 1.6b, the motors' heat and dirt, on 68): re-recorded on the 3360-byte record. Audited case by case: without
        // the heat (ContactSpec.MotorHeat off) over its first 3168 bytes model 68's pin (Model68ContactHash), every record and event, the heat's block
        // zero on every record (GoldenFlightTests.WithoutTheHeatEachGoldenIsModel68s); with it every record moves from the first powered
        // step (the windings take their current's I²R at once).
        // Model 70: 0x156940B66C279FBB.
        // Model 65: 0x1CA80F585605010C. Model 69 (D-086: no airmode, FcSettings.Default's): re-recorded on 65. Audited case by case:
        // with airmode on it is model 65's pin, every record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel65s,
        // flightbench --golden), so airmode is the whole move. It leaves 65's path at step 9 and keeps its course: at most 6.8
        // mm and 0.95° apart, 3 impacts as 65's, at rest 0.2495 m up on 4 pairs, 4.7 mm from 65's rest.
        // Model 73 (the physics integration 2 with D-086's controller, 69 merged onto 70): re-recorded. Audited case by case: with airmode on it is model 70's pin (Model70ContactHash), every
        // record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel70s, flightbench --golden), so the controller is the
        // whole move against 70; without airmode, the heat off, over model 63's 3040 bytes it is model 69's (Model69ContactHash;
        // WithAirmodeEachGoldenIsModel65s), so the heat is the whole move against 69. It leaves 70's path at step 9 and keeps its course: at most 3.5 mm and
        // 0.71° apart, 3 impacts as 70's, at rest 0.2496 m up on 4 pairs, 2.0 mm from 70's rest.
        // Model 72 (p7f-damage 1.6's losses: the arms in their plane, the gyro's range): re-recorded on the 3344-byte record. Audited
        // case by case (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel68s): with the clean sensors model 68's pin over its 3168
        // bytes, every record and event, the arms' block zero on every record; with them the flight moves from step 9 (twist at most 0.048°, arm load 0.0014, the gyro's peak 161.7 °/s), the same 3 impacts, at rest 0.2495 m up on 4 pairs.
        // Model 73: 0x04F84E056E6150DB. Model 72: 0x63DB5A624E7CD561.
        // Model 75 (the physics integration 2 with the losses, 72 merged onto 73): re-recorded on the 3536-byte record. Audited
        // case by case: with the clean sensors over its first 3360 bytes model 73's pin (Model73ContactHash), every record and
        // event, the arms' block zero (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel77s); with airmode on and the heat off,
        // over model 68's 3168 bytes and the arms' block, model 72's pin (Model72ContactHash; WithAirmodeAndWithoutTheHeatEachGoldenIsModel72s).
        // Against 73 from step 3, within 0.05 mm and 0.01°, the same 3 impacts and rest (0.2496 m up on 4 pairs); against 72 at most 11.7 mm and 0.94°, at rest 3.4 mm apart.
        // Model 75: 0x7F03EE80D3FB7004.
        // Model 76 (D-087, the edgewise flow's thrust and torque): re-recorded on 75's record. Audited case by case: without
        // the edgewise flow (RotorFlappingSpec.EdgewiseThrust off) model 75's pin (Model75ContactHash), every record and event
        // (GoldenFlightTests.WithoutTheEdgewiseFlowEachGoldenIsModel75s). With it the flight moves from step 9; at most 11.9 mm and
        // 0.61° apart, the same 3 impacts, at rest 0.2497 m up on 4 pairs, 2.2 mm from 75's rest.
        // p7b-airframe design 3f: re-recorded (model 90's own-wake law: model 90's pin); from step 10, at most 1.3 mm and 0.11°, 3 impacts as
        // before, at rest 0.4 mm from 90's end.
        // p7b-airframe design 3g (model 94): re-recorded (model 92's level: model 93's pin); from step 10, at most 29.8 mm and 1.15°, 3 impacts
        // as before, at rest 6.9 mm from 93's end.
        // p7b-airframe design 3h: re-recorded (model 94's clipped branch: model 94's pin); from step 9, at most 2.2 mm and 0.17°, the same 3 impacts, at rest 0.7 mm from 94's end.
        // p7c-wind design 16: re-recorded (the one-scale field: model 98's pin, 0x0272A8D23EE8C1B8); the same records for the first 216
        // steps (every point under the cover's 0.3 m still layer until the climb), then at most 21.4 mm and 0.79° apart, the largest
        // body rate 107 °/s against 87 (the Calm gusts near the ground at the touchdown's bounce), the same 3 impacts, at rest 0.2491 m
        // up on 4 pairs, 18.2 mm from 98's end.
        // w17-four-legs 1.3 (the four legs on their tips, photo W's aluminium legs in printed sockets): re-recorded once; was model 105's 0x6E2473430C3C1DA3 (Model105ContactHash, kept with the skids' fixture and the switch, OnTheSkidsEachGoldenIsModel105s). It moves by the four legs' tips: set down in belt_bare at the start, then the landing on them (the tips' law, the sockets' play), and the mass.
        // w24-flight-fixes 1.1 (model 111, D-148: the start is a rest state): re-recorded once; was model 110's 0xBD2FEF11CC86E12D. Audited: with
        // model 110's start pose (the four tips' own, a temporary switch, not kept) the flight is that pin, every record and event; at rest it
        // moves from step 0 alone, the start's play taken up (0.059 mm and 0.014° from 110's start, on its four tips as before), then at most
        // 2.9 mm and 0.16° apart in the flight, the same 2 impacts, at rest 0.2009 m up on 4 pairs, 0.6 mm from 110's end. Nothing else moved.
        // Model 112 (w24-flight-fixes 1.2, the canister's hang; the w25 contact fixes, PR #339): re-recorded once; was model 111's
        // 0xCBBEDCE46AF76C47. Audited case by case on temporary worktrees (not kept): with drone.json and tether.json as before 1.2 and the
        // contact code as before #339 it is 111's pin, every record and event. The canister alone (0xA93B6206EEE26BFA) moves it from step 0
        // (the set-down on the new mass and hang, 0.54 mm and 0.13° at the first record), at most 27.4 mm and 0.66° apart (the bounce at
        // 1.77 s), the same 2 impacts, at rest 0.2009 m up on 4 pairs, 8.3 mm from 111's end. #339's capsule carry by depth changes no bit of
        // it; the soil's damping over a gripped tip's shaft moves it from step 2, at most 4.4 mm and 0.33° (at 12 s, the tips held by their
        // shafts), at rest 0.2010 m up on 4 pairs, 7.8 mm from 111's end.
        // Model 113 (w26-pid-wobble 1.2, the board's gyro): re-recorded once; was model 112's 0x48AF833293F4BDDE (Model112ContactHash, kept
        // over 3536 bytes on model 112's gyro). Audited case by case: the reading by the sensor's noise from step 0 (0.051 °/s RMS on the
        // standing drone); the pose and the ESC commands from step 8, the first command (steps 0-7 are 112's flight bit for bit). The
        // closed-loop climb, hover and let-down move by the reading at its instants through the chip's sections and by the noise: 0.13 mm
        // and 0.003° at 1 s, 0.14 mm and 0.004° at 8 s, at most 0.97 mm (11.33 s) and 0.035° (11.73 s), on its tips after the cut; the same
        // 2 impacts, at rest 0.2010 m up on 4 pairs, 0.26 mm from 112's end. Without the noise 0.22 mm and 0.006°, the noise alone 0.75 mm
        // and 0.030°; the ideal gyro 0.64 mm and 0.021°.
        // Model 119 (w27-pilot-flight 1.5, the cascade): re-recorded once; was model 117's 0x3AFB85CA84DC9013
        // (Model117ContactHash: with WindSetup.Gaussian the flight is that pin, every record and event). Audited in
        // GoldenFlightTests.WithModel117sAirEachGoldenIsModel117s: in Calm the records are model 117's for 273 steps; at most 10.2 mm and
        // 0.36° apart (under 0.01 m to 10 s), the largest body rate 73 °/s against 68; the same 2 impacts, at rest 0.2010 m up on 4
        // pairs, 4.9 mm from model 117's end.
        // Model 121 (w27-pilot-flight 1.3d part 1, D-174: the class's plant on three blades, the HQ MacroQuad 10x5x3's tables, its
        // 23.3 g props and 8.0e-5 kg·m² rotor, 0.096 ohm): re-recorded once, on model 119's line before model 120's sockets' friction; was model 119's 0x67112BD298387B56 (Model119ContactHash: with model 119's
        // plant, GoldenFlights.WithModel119sPlant, the flight is that pin, every record and event, so the plant is the whole move:
        // GoldenFlightTests.WithModel119sPlantEachGoldenIsModel119s). The records part from step 0. The held stick hovers it lower in duty and higher: over 1.5-2.0 s the
        // duty 40.37 % against 47.19, 6860 rpm against 8409, the bus 31.6 A against 30.3 (the three-blade prop's lower figure of
        // merit), climbing 0.48 m/s against 0.34; 2.20 m up at 4 s against 1.49 (0.71 m apart at most), the largest body rate 56 °/s
        // against 73, at most 2.96° apart; it lands and ends at rest on its four legs, 0.1995 m up against 0.2010, 61.0 mm apart, 2
        // impacts both, legs 11.6 N rear right.
        // On model 120's line (the sockets' friction, its goldens held red until w26-contact-step 1.12 re-records them) the flight
        // reads 0xA471EEDE0AB72B9B, and with model 119's plant 0x5EEA6FBCF891AFB9, the line's own run bit for bit; the plant's duty, rpm and
        // current over 1.5-2.0 s are the numbers above.
        // w26-contact-step 1.15 (D-163: a step that touches takes its contacts in four passes; model 123 since the merge onto the
        // abrasion's 122, flown on the plant's 121): re-recorded once on the cascade's 119 as 0x09DAA46AC00FC3A8, was model 119's
        // 0x67112BD298387B56 (Model119ContactHash). There, with FlightSetup.ContactsInOnePass the flight was that pin, every record and
        // event, so the passes were the whole move: set down on its four tips, it parted from 119's flight at step 0, at most 1.69 mm
        // (11.72 s) and 0.094° (11.47 s) apart, the same 2 impacts, at 12 s 0.2010 m up on 4 pairs (31.9 mm/s against 30.9), 0.75 mm from
        // 119's end. On the sockets' 120 (e5b117aa) the one pass flew that line's own run, 0x5EEA6FBCF891AFB9. On the plant's 121
        // (2a3cbea9) the one pass is the line's own run, which the abrasion's 122 keeps (it moves no golden), Model121ContactHash, every
        // record and event (ContactPassesAuditTests.InOnePassEachGoldenIsModel121s): in passes 0xCA830198DE266F1B, parting at step 0 (set
        // down on its four tips), at most 1.14 mm (11.59 s) and 0.153° (11.68 s) apart, the same 2 impacts, at 12 s 0.1996 m up on 4 pairs
        // both (1.54 mm/s against 1.61), the ends 0.81 mm apart.
        // The pin stays the plant's, held red with 1.2's and the plant's until 1.12 re-records it.
        public const ulong ContactHash = 0xAF8CB2DC4966D210UL, Model121ContactHash = 0xA471EEDE0AB72B9BUL, Model119ContactHash = 0x67112BD298387B56UL, Model117ContactHash = 0x3AFB85CA84DC9013UL, Model98ContactHash = 0x0272A8D23EE8C1B8UL, Model90ContactHash = 0x461C89E4B98BAA7AUL, Model92ContactHash = 0x4B87B519E3D8548BUL, Model94ContactHash = 0x043EEB284B4A8E0AUL;

        /// <summary>The pins at model 59 (the cuts on the props at rest), which every golden flown without the skid's frame keeps
        /// bit for bit over the whole record, every record and event (GoldenFlightTests.WithoutTheFrameEachGoldenIsModel59s).</summary>
        public const ulong Model59ContactHash = 0x23F1CAAA06836829UL, Model59RangeHash = 0x05FA9D844690C592UL,
            Model59TetherHash = 0x1553E92C7C7425BCUL;

        /// <summary>The skid's frame's pins (p7g-legs on the line, model 54, off 51) over model 50's 2816 bytes, which every golden
        /// flown without the cuts (FlightSetup.TetherWithoutCuts), the props at rest (ContactSpec.BladeRest off) and the fiber's
        /// contacts (FlightSetup.TetherWithoutContacts) keeps bit for bit, every record and event (GoldenFlightTests.
        /// WithoutTheCutsTheRestAndTheFiberContactsEachGoldenIsModel54s). Model 51's (the hanging half and the stub) are model
        /// 50's (Model50*Hash), which the flights without the frame too keep.</summary>
        public const ulong Model54ContactHash = 0xB40293EBA12A4258UL, Model54RangeHash = 0x0C2F2D66883FFDE0UL,
            Model54TetherHash = 0xE2CE97AFDB428E8AUL;

        /// <summary>The parents' pins at the physics integration 2 (model 34), which its kept audits fly: p7d-tether's model 31
        /// contact, range and tether goldens over the whole 2008-byte record (WithoutTheGroundTheGoldenFlightsAreModel31s:
        /// without surfaces.json and the layers' area laws), and p7a-ground's model 33 contact and range goldens over model 28's
        /// 1904 bytes (OverModel28sRecordEachGoldenIsModel33s).</summary>
        public const ulong Model31ContactHash = 0x89EEA4CA37C2ACD0UL, Model31RangeHash = 0xE29C5993A913A2B6UL, Model31TetherHash = 0xA8BD64033E8EBFBDUL,
            Model33ContactHash = 0x37C4BFF09B9C22E2UL, Model33RangeHash = 0xCA3CC415DC86A197UL;

        /// <summary>The physics integration 2's pins (model 34), which every golden flown on model 34's yaw I (Model34YawI) keeps
        /// bit for bit, every record and event (GoldenFlightTests.OnModel34sYawIEachGoldenIsModel34s, the kept audit of
        /// Betaflight's yaw I at model 36). The tumble has no rotors and keeps model 34's TumbleHash.</summary>
        public const ulong Model34PoweredHash = 0x68F588AF6D73D471UL, Model34RainPoweredHash = 0x947B8DD37255DDB4UL,
            Model34ContactHash = 0xE4C64497E36A0322UL, Model34RangeHash = 0x1547C72C382DC357UL, Model34TetherHash = 0x0B0C0D39CDE821F4UL;

        /// <summary>The two kept audits' range flights with the layers' area laws as model 38 flies them, with the buried face
        /// (ContactModel.Buried): p7a-ground's model 33 over model 28's 1904 bytes (OverModel28sRecordEachGoldenIsModel33s) and
        /// the flight on model 34's yaw I (OnModel34sYawIEachGoldenIsModel34s). With the buried face off (a temporary edit,
        /// reverted, at physics-integration-2--latch) each is Model33RangeHash and Model34RangeHash bit for bit, every record and
        /// event, so the buried face is the whole of each move; the audits flown without the area laws keep their pins (no
        /// layer, no buried face).</summary>
        public const ulong Model33RangeOn38Hash = 0x83945BE7D69BFA11UL, Model34RangeOn38Hash = 0xC961D6B865107711UL;

        /// <summary>
        /// The contact flight with the line (p7d-tether 1.6, first recorded with ModelVersion 31): FlyContact's flight on the
        /// stub's floor with tether.json's line laid from 3 m behind (the table's launch) and drone.json's coil, half paid out at
        /// the nominal loadout: it takes off, hovers 1 m up, comes down and lands with the line paying out, its span and trail
        /// in the step and its pull on the drone. Hashed over the whole record with its events. Against FlyContact without the line
        /// it moves from step 3 (the laid line's weight and its pull at the exit, at most 0.031 N) and keeps its course: at most
        /// 6.7 mm and 0.10° from it, 5 impacts against 5, at rest at the same 0.2519 m, 2.4 mm aside; 0.073 m paid out, the chain
        /// at 15 nodes, the trail at 8 points, no clip, safe step or wedge.
        /// Model 31: 0xA8BD64033E8EBFBD. The physics integration 2 (ModelVersion 34): re-recorded on the floor's belt_bare as
        /// surfaces.json's soil (FlyContact's default since model 27). Audited: without surfaces.json it is model 31's pin, every
        /// record and event (WithoutTheGroundTheGoldenFlightsAreModel31s). It moves from step 2 (the soil) and keeps its course:
        /// within 46 mm and 1.5 deg of model 31's path, 4 impacts against 5, at rest at 0.2497 m against 0.2519, 29.5 mm aside,
        /// its skids 2.1–2.2 mm into the soil; the line as on model 31 (0.073 m paid out, 15 nodes, the trail at 8 points, no
        /// clip or wedge), the chain's energy check taking 2 safe steps (none on model 31). Against the contact golden without
        /// the line it moves from step 3, as on model 31, and stays within 6.7 mm and 0.04 deg of it, at rest 0.4 mm aside.
        /// Model 34: 0x0B0C0D39CDE821F4. Betaflight's yaw I (ModelVersion 36), audited as the contact flight: on model 34's yaw I
        /// it is model 34's pin (the kept test). It moves from step 10 and keeps its course: within 0.5 mm and 0.08° of model
        /// 34's path, 4 impacts, at rest at the same 0.2497 m, 0.3 mm aside; the line as on model 34 (0.073 m paid out, no
        /// wedge), the chain's energy check taking 1 clip and 1 safe step (model 34: none and 2).
        /// Model 38: 0x318B90FF21403E3B. The physics integration 2 with p7f-damage (ModelVersion 40), audited as the contact
        /// flight: without props.blade, over 2008 bytes, model 38's pin, every record and event (WithoutTheBladeEachGoldenIsModel38s);
        /// the strikes off the same bits; p7f-damage has no line, so it has no parent pin there. It moves from step 9 against
        /// model 38's and keeps its course: within 12.5 mm and 0.80° of its path, 4 impacts, at rest at the same 0.2497 m, 9.3 mm
        /// aside; against the contact golden without the line it moves from step 3, as since model 31, and stays within 6.8 mm
        /// and 0.16° of it, at rest 1.2 mm aside; the line as on model 38 (0.073 m paid out, 15 nodes, the trail at 8 points, no
        /// wedge), the chain's energy check taking no clip or safe step (model 38: 1 and 1).
        /// Model 44: 0x40D840364F986978. The physics integration 2 with p7g-legs (ModelVersion 46), audited as the contact
        /// flight: on model 26's legs, over 2392 bytes, model 44's pin, every record and event (OnModel26sLegsEachGoldenIsModel44s);
        /// the law off the same 2392 bytes, the strikes off the same bits; p7g-legs has no line, so it has no parent pin there.
        /// It moves from step 1 against model 44's and keeps its course: within 96.4 mm and 1.67° of its path, 3 impacts against
        /// 4, at rest at 0.2494 m against 0.2497, 77.7 mm aside; against the contact golden without the line it moves from step
        /// 3, as since model 31, and stays within 6.8 mm and 0.06° of it, at rest 0.9 mm aside; the line paying out 0.075 m, 15
        /// nodes, the trail at 7 points, no clip or wedge, the chain's energy check taking 1 safe step. Every leg intact.
        /// On p7d-tether 1.6b (unity/physics/physics-integration-2--fountain, its ModelVersion 47 on model 44), the fountain and the
        /// ground vortex in the line's air: 0x58966ACA34ED8ED2; on design 4's field (FlightSetup.TetherDesign4Air) model 44's pin,
        /// every record and event. It moved from step 14, the motors' first thrust after the arming (their wakes land, the rear
        /// pair's wall jets meet under the line and their fountain moves it, so the exit's pull), and kept its course: within 1.8
        /// mm and 0.50° of model 44's path, the same 94 events, at rest at the same 0.2497 m, 0.6 mm aside; the line as on model
        /// 44 (0.073 m paid out, 15 nodes, the trail at 8 points, no wedge), the chain's energy check taking 1 safe step (none)
        /// and 8537 corrections (8179).
        /// Model 46: 0xFE34B0491C406118. The physics integration 2 with the tip slide and the fountain (ModelVersion 48), audited
        /// as the contact flight: on design 4's field, over 2784 bytes, model 46's pin, every record and event, and on model 26's
        /// legs, over 2392 bytes, p7d-tether 1.6b's model 47 pin (WithoutTheFountainEachGoldenIsModel49s,
        /// OnModel26sLegsEachGoldenIsModel47s); the tip slide off the same bits (no disc cuts the soil: 0 blade passes). It moves
        /// from step 13, the motors' first thrust after the arming, and keeps its course: within 0.76 mm and 0.10° of model 46's
        /// path, the same 65 events, 3 impacts, at rest at 0.2495 m against 0.2494, 0.6 mm aside; against the contact golden
        /// without the line it moves from step 3, as since model 31, and stays within 6.8 mm and 0.05° of it, at rest 1.4 mm aside;
        /// the line as on model 46 (0.075 m paid out, 15 nodes, the trail at 7 points, no clip or wedge), the chain's energy check
        /// taking no safe step (1) and 7280 corrections (7617). Every leg intact.
        /// p7g-legs 1.4 (ModelVersion 49), audited as the contact flight: with the lever off model 46's
        /// pin over its 2784 bytes, every record and event, the lean zero (WithoutTheLeverEachGoldenIsModel48s); with it, from step 3,
        /// within 1.8 mm and 0.84° of model 46's path, at rest 0.2494 m up as 46's, 1.4 mm from its rest; the line paying out 0.075 m,
        /// 15 nodes, the trail at 7, 1 safe step, no clip or wedge, as 46's; every leg intact.
        /// Model 48: 0x6A5EB8044CD5F1E2. The physics integration 2 with the legs' lever (ModelVersion 50), audited as the contact
        /// flight: with the lever off model 48's pin over 2784 bytes and on design 4's air model 49's over the whole 2816, every
        /// record and event (WithoutTheLeverEachGoldenIsModel48s, WithoutTheFountainEachGoldenIsModel49s); so the lever and the
        /// fountain compose and each parent's mechanism is the whole of the move against the other. Against model 49's path it
        /// moves as model 48 moved from 46 (the attitude by an ulp from step 4, the position from step 14, the motors' first
        /// thrust): within 1.3 mm and 0.15°, the same 71 events, 3 impacts, at rest 0.2495 m against 0.2494, 1.0 mm aside; against
        /// model 48's from step 3 (the standing skids on their levers): within 2.0 mm and 0.82°, 71 events against 65, at rest
        /// 0.2495 m as 48's, 1.2 mm aside; the largest lean 9.5 mm; the line as on both (0.075 m paid out, 15 nodes, the trail at 7
        /// points, no clip or wedge), the chain's energy check taking 1 safe step (48: none, 49: 1). Every leg intact.
        /// Model 50: 0x316A98D76AD4F03F (Model50TetherHash). p7d-tether 1.7 (ModelVersion 53): re-recorded with the fiber's contacts.
        /// Audited: without them (FlightSetup.TetherWithoutContacts) it is model 50's pin, every record and event
        /// (FiberContactTests.WithoutTheFiberContactsEachGoldenIsModel50s, flightbench --golden), and no other golden flies the
        /// line. With them the line's first contact is at step 309, the motors' spool-up: the rear pair's fountain lifts the piece
        /// rising to the exit into the stack's plates, the coil's belly and the payload's aft (θ up to 1.42 rad, T up to 0.61 N),
        /// where it is held; the drone leaves model 50's path at step 660 (the parts' reactions, up to 0.145 N over 132 steps) and
        /// stays within 0.59 mm and 0.025° of it, 3 impacts as 50's, at rest 0.2495 m up as 50's, 0.29 mm aside; 161 events
        /// against 71 (the FiberContact and FiberSlip events); the line 0.0757 m paid out against 0.0753, 20 nodes against 15 (7
        /// contact nodes put in), the trail at 7 points as 50's, no wedge; the energy check took 51 safe steps (50's: 1) and 16
        /// clips (0), the parts' slots near the exit (labelled numerical damping); 80 shape queries over the flight.
        /// Model 55 (the physics integration 2 with the fiber's contacts, 53 merged onto 51): kept, not re-recorded. No leg parts
        /// in it, so with the hanging half's give and the stub's spring on or off it is 1.7's pin (GoldenFlightTests.
        /// WithoutTheHangingGiveEachGoldenIsModel53s), and without the fiber's contacts model 51's, which is model 50's
        /// (WithoutTheHangingGiveEachGoldenIsModel50s).
        /// p7f-damage 1.3b (model 52, off 50): re-recorded on the 2944-byte record as 0x053EF845C2E62E3F (Model52TetherHash), audited
        /// as the others: over its first 2816 bytes model 50's pin, every record and event, with the props at rest on and off,
        /// the block zero (WithoutARestingPropEachGoldenIsModel50s); on design 4's air model 49's pin over those 2816 bytes.
        /// Model 57 (the physics integration 2 with the props at rest, 52 merged onto 55): re-recorded on the 2944-byte record, the
        /// zero block alone. Audited case by case: over its first 2816 bytes it is 55's pin (1.7's, Model53TetherHash), every
        /// record and event, with the props at rest on and off and the block zero (GoldenFlightTests.
        /// WithoutARestingPropEachGoldenIsModel55s): the line never meets a resting blade here (its blades are shapes only before
        /// the arming and after the disarm, and the line's first contact is at step 309, the spool-up); without the fiber's
        /// contacts, with the hanging give on and off, it is model 52's pin over the whole record (WithoutTheFiberContactsAndThe
        /// HangingGiveEachGoldenIsModel52s). No other golden moved: each is 52's pin.
        /// p7d-tether 1.8 (model 56, off 55, the cuts and the link): re-recorded. Audited (GoldenFlightTests.WithoutTheCutsEachGoldenIsModel55s):
        /// without the cuts (FlightSetup.TetherWithoutCuts) it is model 55's pin (Model55TetherHash), every record and event; with
        /// them every record is model 55's up to step 7269, the events but FiberSection's 17 first reads at the drone's parts too,
        /// where rotor 2's disc cuts the line at its tip (the crossing 0.127 m from the hub, T 0.031 N) as the drone settles on
        /// its legs: the piece the rear pair's fountain lifts into the stack's plates crosses the disc's tip circle. The link is
        /// Broken from there, the failsafe disarms 1.5 s later (DROP), and a near piece of 10 nodes hangs from the exit, its free
        /// end at the drone's parts (1661 FiberContact and 2410 FiberSlip events in the 2.7 s after: its slots set afresh as the
        /// free end flutters, against 47 and 43 on model 55's whole flight). A known risk, not tuned:
        /// the fuselage's blocking of the rear fountain is not modelled (1.8's note).
        /// Model 59 (the physics integration 2 with the cuts, 56 merged onto 57): re-recorded on the 2944-byte record, 56's flight
        /// and the zero block. Audited case by case: without the cuts it is model 57's pin (Model57TetherHash), every record and
        /// event, and with them every record is 57's up to step 7269, rotor 2's disc again (its blade at 114.56 m/s: a turning
        /// rotor, far above ContactSpec.BladeRestSpeed; GoldenFlightTests.WithoutTheCutsEachGoldenIsModel57s); over model 50's
        /// 2816 bytes it is model 56's pin (Model56TetherHash), every record and event, with the props at rest on and off, the
        /// block zero on every record: no blade rests on anything and the line never meets a resting one, before the break or
        /// through the near piece's hang, the disarm and the spin-down (WithoutARestingPropEachGoldenIsModel56s). No other golden
        /// moved: each is 57's pin.
        /// The skid's frame fore and aft (ModelVersion 54, off model 51's 0x316A98D76AD4F03F, model 50's: no golden parts a leg):
        /// re-recorded as 0xE2CE97AFDB428E8A (Model54TetherHash) on the 2816-byte record, without the fiber's contacts, audited as the contact flight: without the frame model 51's pin, every record and event
        /// (model 54's WithoutTheFrameEachGoldenIsModel51s; since 60 WithoutTheHangingGiveEachGoldenIsModel50s). With it, it moves from step 3 and keeps its course: within 17.6 mm and 0.49° of
        /// model 51's path, 3 impacts, at rest 0.2494 m against 0.2495, 13.8 mm aside; the largest lean 8.0 mm; every leg intact.
        /// The physics integration 2 with the skid's frame (ModelVersion 60, 54 merged onto 59): re-recorded. Audited case by
        /// case: without the frame it is model 59's pin, every record and event (GoldenFlightTests.WithoutTheFrameEachGoldenIs
        /// Model59s); without the cuts, the fiber's contacts and the props at rest, over model 50's 2816 bytes, the frame's model
        /// 54 pin (WithoutTheCutsTheRestAndTheFiberContactsEachGoldenIsModel54s); every older audit flies WithoutTheFrame beside its
        /// own switch and keeps its pin. With the frame the drone leaves 59's path at step 3 (the standing skids along the skid on
        /// the frame's give) and keeps its course: within 22.59 mm and 0.724° of it, 3 impacts, at rest 0.2500 m up against
        /// 0.2501 on 4 pairs, 0.32 mm aside; the largest lean 3.26 mm (3.55); every leg intact. The line breaks as at 59, by the
        /// same mechanism at the same place, 35 steps later: rotor 2's disc at its tip at step 7304 (59: 7269), the crossing
        /// 0.1260 m from the hub (0.1265), T 0.012 N (0.031), the blade at 113.70 m/s (114.56: a turning rotor, never a resting
        /// one), as the drone settles on its legs: the frame's stiffer fore-aft give changes how the drone settles, and the piece
        /// the rear fountain lifts crosses the tip circle a little later. Then a near piece of 11 nodes (10) hangs from the exit
        /// and the failsafe disarms (DROP); 0.0756 m paid out (0.0757), 11 nodes (10), the trail at 20 points as 59's, 2 clips
        /// (0) and 9 safe steps (3) in the near piece's flutter, 0 wedges, 0 dips, 18 sections read (17); 2095 events against
        /// 4150 (fewer FiberContact and FiberSlip churn at the near piece's free end). 1.8's known risk (the fuselage's blocking
        /// of the rear fountain is not modelled), not tuned.
        /// Model 58 (p7f-damage 1.5, the motors' bells): re-recorded on the 3040-byte record. Audited case by case: over its first
        /// 2944 bytes model 57's pin (Model57TetherHash), every record and event, with the bells on and off, the block zero
        /// (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel57s); without the fiber's contacts model 52's pin over those bytes.
        /// Model 63 (the physics integration 2 with the bells, 58 merged onto 60): re-recorded on the 3040-byte record, 60's flight
        /// and the bells' zero block. Audited case by case: over model 57's 2944 bytes model 60's pin (Model60TetherHash), every record
        /// and event, with the bells on and off, the block zero on every record (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel60s):
        /// no motor's band touches anything in it; without the skid's frame and the cuts model 58's pin (Model58TetherHash) over the whole record
        /// (WithoutTheFrameAndTheCutsEachGoldenIsModel58s).
        /// So the tether golden still breaks as at 60: rotor 2's disc at its tip at step 7304, the failsafe to Disarmed, a near
        /// piece of 11 nodes, 2 clips and 9 safe steps, 0 wedges: no bell touches the line's pieces or the ground through it.
        /// Model 61 (the drone's body over the fountain, RotorAir's blocking by the drone's contact shapes): re-recorded as
        /// 0xA4500FA43C5CE196. Audited case by case: with the fountain through the body (FlightSetup.TetherFountainThroughBody)
        /// it is model 59's pin (Model59TetherHash), every record and event (GoldenFlightTests.
        /// WithoutTheBodysBlockingEachGoldenIsModel59s); with the body the records part from 59's where the line first lies
        /// in the coil's lee (the piece over its aft cap, under the stack), and rotor 2's disc still cuts the line at its tip
        /// as the drone settles, now at step 7265: the piece cut rises behind the coil's aft pole, between the rear discs, where
        /// no part of the body stands over the fountain. Every older kept audit flies through the body (FlyContact's body:
        /// false, and a line without its cuts or contacts is older still). No other golden moved.
        /// Model 64 (the body over the fountain and D01's canister): re-recorded. Audited case by case: on model 63's drone.json (the
        /// old coil, Model63Drone, its line out of the old rear cap: Model63Tether) with the fountain through the body it is model
        /// 63's pin (Model63TetherHash), every record and event; with 61's blocking on the old coil it is the merge's pin
        /// (Model63BodyTetherHash, 0xEF11D87EFFD6402B): records 63's until the piece on the coil's cap enters its lee, and rotor 2's
        /// disc cuts the line at its tip at step 7349 (63: 7304), the blade at 115.29 m/s (GoldenFlightTests.
        /// OnTheOldCoilEachGoldenIsModel63s). On the canister it leaves the old coil's path at the first step (the mass build), keeps
        /// its course (3 impacts, at rest 0.2495 m up on 4 pairs, 24.8 mm and 0.52° from the merge's rest) and **the line stays
        /// whole**: launched along the nozzle's lead to the ground 0.31 m behind the exit, it leaves the tip aft and down, below
        /// and behind the rear discs, and no segment crosses a disc through the liftoff, the hover, the landing and the spin-down;
        /// 0.2300 m paid out (0.0757), 15 nodes (9), the trail at 7 points (19), 4 clips (57) and 23 safe steps (11), 0 wedges, 0
        /// dips, 16 sections read (18). Every older kept audit flies the old coil.
        /// Model 62 (the line held between the drone's parts, p7d-tether 1.7's part slots, on 59): re-recorded. Audited case by
        /// case (GoldenFlightTests.WithoutTheCoulombHoldEachGoldenIsModel59s, flightbench --golden): with the known-wrong 0-force
        /// hold (FlightSetup.TetherZeroForceHold: model 59's chain) it is model 59's pin (Model59TetherHash), every record and
        /// event; with a part holding the line only by what presses it, every record is 59's for 7204 steps (the line's slots on
        /// the stack, the coil and the payload differ from the spool-up, their events from the 55th, but the parts' reactions are
        /// 59's to the bit until then), and rotor 2's disc cuts the line at step 7258 as the drone settles (59's: 7269), T 0.024 N
        /// (0.031): 1.8's known risk, the same mechanism and place. 248 events against 4150 (the near piece's slots no longer
        /// churn at the parts: 1.8's finding 7); no wedge; 2 safe steps against 3. No other golden flies the line: each keeps its
        /// pin.
        /// Model 62 again (unlanded; a shape met by its own face at each node, and the safe pass leaving free slots free unless
        /// the solve ends their node inside): re-recorded from 0x61BFE96EC1C84A80. Audited: with model 62's first chain and the
        /// faces it is that pin (the faces alone move nothing here); with the safe pass's rule every record is that pin's for
        /// 277 steps, to the spool-up's first safe step, where the old pass held every free slot; before the break its fiber
        /// events match (133 against 136 in steps 7000–7999); rotor 2's disc cuts the line at step 7338 as the drone settles
        /// (the pin's 7258), the same mechanism and place, T 0.014 N (0.024); no wedge, 6 safe steps against 2; 1051 events against
        /// 248, the near piece's slips on the parts after the break (1.8's finding 7, its volume 1.13's). With the 0-force hold
        /// (model 59's chain, its safe pass included) it is still Model59TetherHash.
        /// Model 65 (the physics integration 2 with the fiber's chain fixes, 62 merged onto 64): re-recorded. Audited case by case:
        /// with the known-wrong 0-force hold (FlightSetup.TetherZeroForceHold: 64's chain, its hold and its safe pass) it is model
        /// 64's pin (Model64TetherHash), every record and event (GoldenFlightTests.WithoutTheCoulombHoldEachGoldenIsModel64s); on
        /// model 63's drone.json through the body, without the skid's frame, over model 57's 2944 bytes it is model 62's pin
        /// (Model62TetherHash) with the rules and model 59's with the hold (WithoutTheCoulombHoldEachGoldenIsModel59s). With the
        /// rules on the canister every record is 64's for 31 steps, to the spool-up's first safe step (both chains take it at step
        /// 31; 64's safe pass held every free slot speculative, 65's leaves them free): the drone stays within 0.039 mm and 0.0012°
        /// of 64's path and comes to rest where 64's does (within 0.01 mm, 0.2495 m up), 3 impacts as 64's; the line stays whole,
        /// 0.2300 m paid out, 15 nodes, the trail at 7 points, 16 sections read, 0 dips, 0 wedges, as 64's; 3 safe steps (23) and 3
        /// clips (4); 81 events as 64's, every kind's count 64's (30 ContactMade, 22 ContactBroken, 3 Impact, 16 FiberSection, 5 and
        /// 5 of the vortex ring), the first 28 the same, then 64's three FiberSection reads at step 32 come later. No other golden
        /// flies the line: each keeps its pin.
        /// Model 66 (p7f-damage 1.6, the shafts and the bearings): re-recorded on the 3168-byte record. Audited case by case: over its
        /// first 3040 bytes model 63's pin (Model63TetherHash), every record and event, with the shafts on and off, the block zero
        /// (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel63s): rotor 2's disc cuts the line, nothing harder, and its legs land.
        /// Model 68 (the physics integration 2 with the shafts, 66 merged onto 65): re-recorded on the 3168-byte record. Audited case
        /// by case: over its first 3040 bytes model 65's pin (Model65TetherHash), every record and event, with the shafts on and off,
        /// the block zero (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel65s): the line stays whole on the canister, no disc meets
        /// anything hard and the legs land, so no shaft passes its yield and no bearing its static rating; on model 63's drone through
        /// the body, with the 0-force hold and no blade root, model 66's pin over the whole record (rotor 2's disc cuts the line,
        /// OnModel63sDroneEachGoldenIsModel66s).
        /// </summary>
        /// Model 70 (p7f-damage 1.6b, the motors' heat and dirt, on 68): re-recorded on the 3360-byte record. Audited case by case: without
        /// the heat (ContactSpec.MotorHeat off) over its first 3168 bytes model 68's pin (Model68TetherHash), every record and event, the heat's block
        /// zero on every record (GoldenFlightTests.WithoutTheHeatEachGoldenIsModel68s); with it every record moves from the first powered
        /// step (the windings take their current's I²R at once).
        /// Model 70: 0x7A350488F265056C.
        /// Model 65: 0xEC47127E19B6CF53. Model 69 (D-086: no airmode, FcSettings.Default's): re-recorded on 65. Audited case by case:
        /// with airmode on it is model 65's pin, every record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel65s,
        /// flightbench --golden), so airmode is the whole move. It leaves 65's path at step 9 and keeps its course: at most 7.2
        /// mm and 1.04° apart, 3 impacts, the line whole (0.231 m paid out against 0.230), at rest 5.0 mm from 65's.
        /// Model 73 (the physics integration 2 with D-086's controller, 69 merged onto 70): re-recorded. Audited case by case: with airmode on it is model 70's pin (Model70TetherHash), every
        /// record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel70s, flightbench --golden), so the controller is the
        /// whole move against 70; without airmode, the heat off, over model 63's 3040 bytes it is model 69's (Model69TetherHash;
        /// WithAirmodeEachGoldenIsModel65s), so the heat is the whole move against 69. It leaves 70's path at step 9 and keeps its course: at most 4.1 mm and
        /// 0.74° apart, 3 impacts, the line whole (0.231 m paid out against 0.230), at rest 1.1 mm from 70's.
        /// Model 72 (p7f-damage 1.6's losses: the arms in their plane, the gyro's range): re-recorded on the 3344-byte record. Audited
        /// case by case (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel68s): with the clean sensors model 68's pin over its 3168
        /// bytes, every record and event, the arms' block zero on every record; with them the flight moves from step 9 (twist at most 0.048°, arm load 0.0014, the gyro's peak 158.2 °/s), the line whole, at rest 0.2495 m up.
        /// Model 73: 0x7A7BF412F172A41B. Model 72: 0xC2BD29DB9E191B37.
        /// Model 75 (the physics integration 2 with the losses, 72 merged onto 73): re-recorded on the 3536-byte record. Audited
        /// case by case: with the clean sensors over its first 3360 bytes model 73's pin (Model73TetherHash), every record and
        /// event, the arms' block zero (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel77s); with airmode on and the heat off,
        /// over model 68's 3168 bytes and the arms' block, model 72's pin (Model72TetherHash; WithAirmodeAndWithoutTheHeatEachGoldenIsModel72s).
        /// Against 73 from step 3, within 0.6 mm and 0.04°, 3 impacts, the line whole (0.231 m paid out), at rest 0.5 mm from 73's; against 72 at most 12.1 mm and 0.94°, at rest 3.6 mm apart.
        /// Model 74 (p7d-tether 1.8, the fiber cuts where the pilot says, on 70): re-recorded. Audited case by case: on model 70's
        /// drone.json (Model70Drone, its nozzle straight on the canister's 15°) with model 70's exit, lip and peel (Model70Tether) model
        /// 70's pin (Model70TetherHash), every record and event (GoldenFlightTests.WithTheOldExitAndPeelEachGoldenIsModel70s); on the
        /// nozzle bent to 27.5° with model 70's lip, peel and no edge wear these bits, so the hole's edge, its wear and the peel's
        /// reference leave this golden, whose line never pays out over a wrap that bends it near its strength, and the exit is its
        /// whole move: the launch lays the line from the lower tip along the steeper lead. The line stays whole: 0.2189 m paid out,
        /// 15 nodes, trail 7, 17 sections read, 0 wedges, 6 clips, 83 safe steps (70: 3 and 3), at rest 0.2494 m up. Every golden
        /// without the line keeps its pin (the bent nozzle meets nothing in them).
        /// Model 77's merge (74 onto 73, unity/physics/physics-integration-2--chain-spikes; the merge alone, before 77's chain): re-recorded,
        /// 0x54648DC48823F74E. Audited case by case: with airmode on it is model 74's pin (Model74TetherHash), every record and event
        /// (flightbench --golden), so the controller is the whole move against 74; on model 70's drone.json (Model70Drone) without
        /// airmode, the heat off, over model 63's 3040 bytes it is model 69's (Model69TetherHash), so the bent nozzle is the whole move
        /// against 73. The line stays whole: 0.220 m paid out, 15 nodes, trail 7, 5 clips, 82 safe steps, 0 wedges, at rest 0.2495 m up.
        /// Model 77 (1.8's finding 2, on the merge: the chain's step solved to backward Euler's own by the segments' Newton solves):
        /// re-recorded. Audited case by case: with the known-wrong linear step (FlightSetup.TetherLinearStep)
        /// it is the merge's pin (Model77MergeTetherHash), every record and event, and with airmode on too model 74's (Model74TetherHash;
        /// GoldenFlightTests.WithTheLinearStepTheTetherGoldenIsTheMerges, WithAirmodeEachGoldenIsModel70s, flightbench --golden), so the
        /// chain is the whole move against the merge. It leaves the merge's records at step 27 (the spool-up) and keeps its course: at
        /// most 0.6 mm and 0.05° apart, 3 impacts, the line whole (0.220 m paid out, as the merge's), at rest 0.1 mm from the merge's,
        /// 0.2496 m up; 3733 Newton solves, 3 steps past their budget; 6837 corrections (the merge 6677), 0 safe steps (82), 2 clips (5).
        /// Every golden without the line keeps its pin.
        /// Model 78 (the physics integration 2 with the fiber's Newton step and its cut criteria, 77 merged onto 75): re-recorded on the
        /// 3536-byte record. Audited case by case: with the clean sensors over its first 3360 bytes model 77's pin (Model77TetherHash),
        /// every record and event, the arms' block zero (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel77s); with the linear
        /// step on model 70's drone.json with model 70's exit, lip and peel model 75's (Model75TetherHash; WithTheLinearStepAndThe
        /// OldExitTheTetherGoldenIsModel75s). Against 77 from step 2 (the arms carrying the factory 1/rev), within 0.5 mm and 0.05°,
        /// 3 impacts, the line whole (0.220 m paid out, as 77's), at rest 0.3 mm from 77's; against 75 at most 0.6 mm and 0.06°, at
        /// rest 0.4 mm apart (75 paid out 0.231 m from the straight nozzle). 3494 Newton solves (77: 3733), 4 steps past their
        /// budget (77: 3), 2 clips, 0 safe steps, 0 wedges, 0.2496 m up. Every golden without the line keeps its pin.
        /// Model 75: 0xF792F9225BCA52E9. Model 77: 0xE8890ECCC20EAB59.
        /// Model 76 (D-087, the edgewise flow's thrust and torque): re-recorded on 75's record. Audited case by case: without
        /// the edgewise flow (RotorFlappingSpec.EdgewiseThrust off) model 75's pin (Model75TetherHash), every record and event
        /// (GoldenFlightTests.WithoutTheEdgewiseFlowEachGoldenIsModel75s). With it the flight moves from step 9; at most 11.9 mm and
        /// 0.61° apart, 3 impacts, the line whole (0.235 m paid out against 0.231), at rest 2.0 mm from 75's.
        /// Model 76: 0x7122003D41C5E7BC. Model 78: 0x986F2B87C9E6E17D.
        /// Model 79 (the physics integration 2 with the climb's edgewise thrust and the fiber's Newton step, 76 merged onto 78):
        /// re-recorded on the 3536-byte record. Audited case by case: without the edgewise flow's thrust and torque model 78's pin
        /// (Model78TetherHash), every record and event (GoldenFlightTests.WithoutTheEdgewiseThrustEachGoldenIsModel78s); with the
        /// known-wrong linear step on model 70's drone.json with model 70's exit, lip and peel model 76's (Model76TetherHash;
        /// WithTheLinearStepAndTheOldExitEachGoldenIsModel76s). Against 78 from step 9 (the spool-up, the rotors' first edgewise
        /// flow), within 11.9 mm and 0.59°, 3 impacts, the line whole (0.224 m paid out against 0.220), at rest 0.2497 m up, 2.2 mm
        /// from 78's: 76's move against 75 (11.9 mm, 0.61°, at rest 2.0 mm apart). Against 76 from step 1 (the line laid from the
        /// bent nozzle), within 0.6 mm and 0.04°, at rest 0.6 mm apart (76 paid out 0.235 m from the straight nozzle). Every golden
        /// without the line keeps its pin (76's).
        /// Model 84, extended by w3-farmland-ground 2.4 (the laid line rests and freezes: a node at rest by its stuck holds, a span
        /// held still between supports freezing with them, the trail's end lifted only by a pull its laid run's friction cannot
        /// hold, a laid turn held against the spacing law): re-recorded. Audited case by case: with the known-wrong sliding trail
        /// (FlightSetup.TetherSlidingTrail) it is model 79's pin, 0x0CF4962A5D6DB24A (Model79TetherHash), every record and event,
        /// which models 80–84 kept (flightbench --golden, GoldenFlightTests.WithTheSlidingTrailTheTetherGoldenIsModel79s), so the
        /// trail is the whole move. The records are the same to step 5781; at step 5782, in the descent, a node the floor holds
        /// behind the drone (its holds stuck, the node ringing on them faster than the sliding trail's 5 mm/s) freezes into the
        /// trail, which then holds one point more than 79's until step 10000. At rest 0.07 mm (x) and 0.38 mm (z) from 79's,
        /// 0.2497 m up; the line whole, 0.224 m paid out, 15 nodes and trail 7 as 79's. Every golden without the line keeps its
        /// pin, and every kept audit of an older line flies the sliding trail (FlyContact), so each keeps its own.
        /// p7d-tether design 18 (the lip's point-contact law with the bore's entry, μ_l 0.45, G₀ over the light and conventional
        /// bands; and the fiber's contacts: an overlap a slot's new plane makes held, not thrown, CableContact.Sunk; the capstans'
        /// slides no longer stretching the exit's segment past the spool's law, CableChain.SpoolAfterSlide; a crest's node never
        /// stretching its segment, the shortfall drawn from the pack; the model number is the orchestrator's at the merge): re-recorded. Audited case by case: with
        /// the known-wrong line before design 18 (FlightSetup.TetherBeforeDesign18) on models 74–88's μ_l 0.3 and G₀ band
        /// (Model88Tether) it is model 88's pin, 0xF74FECF3FEF4F329 (Model88TetherHash), every record and event
        /// (GoldenFlightTests.WithTheLineBeforeDesign18TheTetherGoldenIsModel92s, with model 90's own wake too), and every kept audit of an older line keeps its
        /// own pin flying it. The records differ from step 1 (the spool's factor and the flight's G₀ enter the line's first step);
        /// at most 5.0 mm and 0.03° apart, the ends 1.8 mm apart, 0.2497 m up, 3 impacts; the line whole, 0.461 m paid out against
        /// 0.224: this seed's G₀ is now from the light pack's band, so the liftoff and the landing draw more line at a lower pull.
        /// Every golden without the line keeps its pin.
        // p7b-airframe design 3f: re-recorded (model 90's own-wake law: model 90's pin); from step 10, at most 1.5 mm and 0.14°, the line whole,
        // 0.224 m paid out as before.
        /// Merged with p7b-airframe design 3f (model 92's own wake, re-pinned there at 0xAC3394DD75D81F71, Model92TetherHash): the
        /// merged flight re-recorded, 0x7FE2C30025663025. Audited case by case, all three ways: with
        /// the line before design 18 it is model 92's pin; with model 90's own-wake law it is design 18's pin on model 90's line,
        /// 0x01ED5FCD190EEA61 (Design18OnModel90TetherHash); with both, model 88's (= model 90's, 0xF74FECF3FEF4F329); each every
        /// record and event (GoldenFlightTests.WithTheLineBeforeDesign18TheTetherGoldenIsModel92s, WithModel90sOwnWakeEachGoldenIsModel90s).
        /// The merged flight against model 92's: from step 1, at most 5.0 mm and 0.03° apart, the ends 1.4 mm apart, 0.2497 m up,
        /// 3 impacts, the line whole, 0.466 m paid out against 0.224.
        // p7b-airframe design 3g (the own wake's level read off its record, model 94), merged onto design 18 (model 93): the merged
        // flight re-recorded, 0x99C789A0CB2EC6B2. Audited case by case, all three ways: with model 92's level and bound
        // (GoldenFlights.Model92WakeLevel) it is model 93's pin, 0x7FE2C30025663025 (Model93TetherHash); with the line before design 18
        // it is 3g's pin on model 92's line, 0x41698A8FFED15F7F (Design3gOnModel92TetherHash); with both, model 92's; each every record
        // and event (GoldenFlightTests.WithModel92sWakeLevelEachGoldenIsModel93s, WithTheLineBeforeDesign18TheTetherGoldenIsModel92s).
        // The merged flight against model 93's: from step 10, at most 29.8 mm and 1.13° apart, the ends 7.0 mm apart, 0.2494 m up,
        // 3 impacts, the line whole, 0.489 m paid out against 0.466.
        // p7b-airframe design 3h: re-recorded (model 94's clipped branch: model 94's pin); from step 9, at most 2.3 mm and 0.17°, the same 3 impacts, the line whole, 0.462 m paid out against 0.489.
        // p7d-tether design 19 (the wash below the rotors with distance: the merged far jet and its landing from any height; model
        // 97), merged onto design 3h (model 96): the merged flight re-recorded, 0xF6ADE19C0945D137. Audited case by case, all three ways:
        // with the 4 R cut-off (FlightSetup.TetherWakeReach4R) it is model 96's pin, 0x436638D62911D1A6 (Model96TetherHash); with
        // model 94's clipped descent branch it is design 19's pin on model 94's line, 0x43A71BFD49CA95B9
        // (Design19OnModel94TetherHash); with both, model 94's, 0x99C789A0CB2EC6B2; each every record and event
        // (GoldenFlightTests.WithTheWakeCutOffTheTetherGoldenIsModel96s, WithTheClippedDescentBranchEachGoldenIsModel94s). Every
        // kept audit of an older line flies the cut-off and keeps its own pin.
        // The merged flight against model 96's: from step 26, at most 0.3 mm and 0.01° apart, the ends 0.2 mm apart, 0.2493 m up,
        // 3 impacts, the line whole, 0.396 m paid out against 0.462.
        // p7d-tether design 20 (the laid line in the rotors' wash, on model 97): re-recorded, 0xB90A040EEF9F938A. Audited: with the
        // airless trail (FlightSetup.TetherAirlessTrail) it is model 97's pin, 0xF6ADE19C0945D137 (Model97TetherHash), every record
        // and event (GoldenFlightTests.WithTheAirlessTrailTheTetherGoldenIsModel97s). Every kept audit of an older line flies the
        // airless trail (FlyContact's airlessTrail, on for every flight other than the tether golden's own) and keeps its pin.
        // p7c-wind design 16 (the field's turbulence by height, on model 98): re-recorded. Audited: with the one-scale field
        // (WindSetup.OneScale) it is model 98's pin, 0xB90A040EEF9F938A (Model98TetherHash), every record and event
        // (GoldenFlightTests.WithTheOneScaleFieldEachGoldenIsModel98s); every kept audit of an older line flies the one-scale field
        // and keeps its pin. The same records for the first 215 steps, then at most 21.4 mm and 0.79° apart (the contact golden's
        // flight), the same 3 impacts, the line whole, 0.418 m paid out against 0.396.
        // p7d-tether design 21 (the line on a member, on model 100): no pin moved. The tether golden's line meets no thin member, no
        // overlap a fresh slot keeps, no stretched run and no abrasive change, so with the line before it
        // (FlightSetup.TetherBeforeDesign21) and without it the flight is model 100's pin, every record and event
        // (GoldenFlightTests.WithTheLineBeforeDesign21TheTetherGoldenIsModel100s); every kept audit of an older line flies the
        // known-wrong (FlyContact's beforeDesign21, on for every flight other than the tether golden's own) and keeps its pin.
        // p7d-tether design 22 (the spool's peel band restated from the published payout of reduced-adhesive and drone packs,
        // 0.01–2 g, on model 103): re-recorded, 0x86F63CCC975F747E. Audited: with models 89–103's band (Model103Peel) it is model
        // 103's pin, 0xF2B1187D0BC04B77 (Model103TetherHash), every record and event (GoldenFlightTests.
        // WithTheOldPeelBandTheTetherGoldenIsModel103s); every kept audit of an older line flies the old band (FlyContact's
        // peelBeforeDesign22, on for every flight other than the tether golden's own) and keeps its pin. The flight's G₀ is the
        // same quantile of the new band, 0.15 g → 0.08 g, and enters the line's first step, so the records differ from step 1: at
        // most 0.6 mm and 0.13° apart, the ends 0.4 mm apart, 0.2491 m up, the same 3 impacts, the line whole, 0.910 m paid out
        // against 0.418 (the lighter pack lets the liftoff and the landing draw more line at a lower pull).
        // p7d-tether design 23 (an unconverged step solved again on the majorizing models, on design 22's line): no pin moved. The
        // tether golden spends its Newton solves on no step (3099 solves, none past the budget), so with the known-wrong
        // (FlightSetup.TetherBeforeDesign23) and without it the flight is design 22's pin, every record and event
        // (GoldenFlightTests.WithTheUnconvergedStepKeptTheTetherGoldenIsDesign22s); every kept audit of an older line flies the
        // known-wrong (FlyContact's beforeDesign23, on for every flight other than the tether golden's own) and keeps its pin.
        // w17-four-legs 1.3 (the four legs on their tips, photo W's aluminium legs in printed sockets): re-recorded once; was model 105's 0x86F63CCC975F747E (Model105TetherHash, kept with the skids' fixture and the switch, OnTheSkidsEachGoldenIsModel105s). It moves by the contact flight's tips and mass under the line.
        // p7d-tether designs 25 and 26 (model 108: the hole's edge's Weibull, a liftoff's empirical cut): re-recorded once; was model
        // 107's 0xDA89DEEA13650512 (Model107TetherHash), which the flight with their known-wrongs keeps, every record and event
        // (GoldenFlightTests.WithoutTheEdgesWeibullAndTheLiftoffLawTheTetherGoldenIsModel107s). Every one of its 12 000 records is
        // the same; its events gain the liftoff's two (begun at step 189, its draw 0.3357; ended at rest at step 10 007, its chance
        // 0.93 % on 1.139 of the weight), and the line is whole.
        public const ulong Model107TetherHash = 0xDA89DEEA13650512UL;

        /// <summary>Model 107's flight on model 111's start at rest (w24-flight-fixes 1.1): the tether golden with designs 25 and 26's
        /// known-wrongs. Audited: on model 110's start it is Model107TetherHash, every record and event; at rest it moves as the golden
        /// does (from step 0 alone), and against the golden at rest every one of its 12 000 records is the same, so designs 25 and 26
        /// still move the events alone. Model 112 (the canister's hang, the tip's shaft damping): re-pinned, was 0x18CF05E500B84AC4; it moves
        /// as the golden does, and its 12 000 records are still the golden's, every one.</summary>
        public const ulong Model107OnTheRestTetherHash = 0x2BB83D69ACEF4A94UL;
        // w24-flight-fixes 1.1 (model 111, D-148: the start is a rest state): re-recorded once; was model 110's 0x7C3CDEA8FADEE683. Audited as
        // the contact golden: with model 110's start pose it is that pin, every record and event; at rest it moves from step 0 alone (0.059 mm
        // and 0.014°), then at most 2.9 mm and 0.16° apart, the same 2 impacts, at rest 0.2009 m up on 4 pairs, 0.6 mm from 110's end, the
        // line whole, 1.394 m paid out against 1.360. Nothing else moved.
        // Model 112 (w24-flight-fixes 1.2, the canister's hang; the w25 contact fixes, PR #339): re-recorded once; was model 111's
        // 0xB3BCF6A365FE5025. Audited as the contact golden: with both parts as before it is 111's pin, every record and event; the canister
        // alone (0x53ECCE4796FF3AA1) moves it from step 0, at most 27.4 mm and 0.68° apart, 8.6 mm from 111's end, the line whole, 0.709 m
        // paid out against 1.394 (tether.json's exit, the nozzle's tip, 27 mm higher and 38 mm further aft); #339's capsule carry changes no
        // bit, and the tip's shaft damping moves it from step 2, at most 4.4 mm and 0.32°, the same 2 impacts, at rest 0.2010 m up on 4
        // pairs, 8.0 mm from 111's end, the line whole, 0.709 m paid out.
        // Model 113 (w26-pid-wobble 1.2, the board's gyro): re-recorded once; was model 112's 0x8B0F57422A8AC0E1 (Model112TetherHash, kept
        // over 3536 bytes on model 112's gyro). Audited as the contact golden: the reading by the noise from step 0 (0.051 °/s RMS
        // standing), the line's state and the pose from step 8, the first command (steps 0-7 are 112's bit for bit, the payout's tension
        // 0.60 mN in both); 0.13 mm and 0.003° at 1 s, 0.13 mm and 0.004° at 8 s, at most 0.92 mm (11.34 s) and 0.035° (11.74 s), the same
        // 2 impacts, at rest 0.2010 m up on 4 pairs, 0.25 mm from 112's end, the line whole, 0.709 m paid out as 112's, one liftoff draw.
        // Without the noise 0.23 mm and 0.008°, the noise alone 0.70 mm and 0.027°; the ideal gyro 2.5 mm and 0.184°, each with the line
        // whole at 0.709 m.
        // Model 119 (w27-pilot-flight 1.5, the cascade): re-recorded once; was model 117's 0x03605E587254CFD3 (Model117TetherHash: with
        // WindSetup.Gaussian the flight is that pin, every record and event). Audited in GoldenFlightTests.WithModel117sAirEachGoldenIsModel117s
        // as the contact golden: in Calm the records are model 117's for 272 steps; at most 9.8 mm and 0.35° apart, the largest body
        // rate 72 °/s against 68; the same 2 impacts, at rest 0.2010 m up on 4 pairs, 4.3 mm from model 117's end, the line whole,
        // 0.712 m paid out against 0.709.
        // Model 121 (w27-pilot-flight 1.3d part 1, D-174: the class's plant on three blades, the HQ MacroQuad 10x5x3's tables, its
        // 23.3 g props and 8.0e-5 kg·m² rotor, 0.096 ohm): re-recorded once, on model 119's line before model 120's sockets' friction; was model 119's 0xBEDD31CCB2247669 (Model119TetherHash: with model 119's
        // plant, GoldenFlights.WithModel119sPlant, the flight is that pin, every record and event, so the plant is the whole move:
        // GoldenFlightTests.WithModel119sPlantEachGoldenIsModel119s). The contact golden's move (the same duty, rpm, bus and heights) with the line: it
        // pays out 8.569 m against 0.712. On model 119's plant the pack stops paying at 2.5 s (1.42 m up); hovering at 2.20 m the
        // hanging line's pull passes this flight's drawn peel (a lightly bonded pack: spool.peel's band 0.01-2 g), so the line pours
        // out of the pack at 1.2-1.6 m/s, its exit tension 0.0011-0.0019 N against 0.0012-0.0014, until the descent shortens it
        // (7.25 s, 1.10 m up); the line whole, 0.1995 m up at the end against 0.2010, 60.4 mm apart.
        // On model 120's line (the sockets' friction, its goldens held red until w26-contact-step 1.12 re-records them) the flight
        // reads 0x13310D3415021C82 (the line 7.930 m paid out against 0.729), and with model 119's plant 0x6626B6350EC7945B, the line's own run bit for bit; the plant's duty, rpm and
        // current over 1.5-2.0 s are the numbers above.
        // w26-contact-step 1.15 (D-163: a step that touches takes its contacts in four passes; model 123 since the merge onto the
        // abrasion's 122, flown on the plant's 121): re-recorded once on the cascade's 119 as 0xC8155C1B1ED1D2C7, was model 119's
        // 0xBEDD31CCB2247669 (Model119TetherHash). There, with FlightSetup.ContactsInOnePass the flight was that pin, every record and
        // event, so the passes were the whole move: set down on its four tips, it parted from 119's flight at step 0, at most 1.57 mm
        // (11.73 s) and 0.094° (11.96 s) apart, the same 2 impacts, at 12 s 0.2010 m up on 4 pairs, 0.57 mm from 119's end, the line whole,
        // 0.712 m paid out as 119's, one liftoff draw. On the sockets' 120 (e5b117aa) the one pass flew that line's own run,
        // 0x6626B6350EC7945B. On the plant's 121 (2a3cbea9) the one pass is the line's own run, which the abrasion's 122 keeps (it moves no
        // golden), Model121TetherHash, every record and event (ContactPassesAuditTests.InOnePassEachGoldenIsModel121s): in passes
        // 0x8636735A180A4F15, parting at step 0 (set down on its four tips), at most 1.15 mm (11.59 s) and 0.151° (11.68 s) apart, the same
        // 2 impacts, 0.1996 m up on 4 pairs both, the ends 0.73 mm apart, the line whole, 8.155 m paid out against 7.930, one liftoff draw.
        // The pin stays the plant's, held red with 1.2's and the plant's until 1.12 re-records it.
        public const ulong TetherHash = 0x1C3B7EFE642C0CA4UL, Model121TetherHash = 0x13310D3415021C82UL, Model119TetherHash = 0xBEDD31CCB2247669UL, Model117TetherHash = 0x03605E587254CFD3UL, Model103TetherHash = 0xF2B1187D0BC04B77UL, Model100TetherHash = 0xF2B1187D0BC04B77UL, Model98TetherHash = 0xB90A040EEF9F938AUL, Model90TetherHash = 0xF74FECF3FEF4F329UL, Model93TetherHash = 0x7FE2C30025663025UL,
            Model94TetherHash = 0x99C789A0CB2EC6B2UL, Model96TetherHash = 0x436638D62911D1A6UL, Model97TetherHash = 0xF6ADE19C0945D137UL;

        /// <summary>The tether golden with p7d-tether design 19's wash on model 94's clipped descent branch (the wash branch's pin
        /// before it merged model 96): the merged flight with Propulsion.ClippedDescentBranch gives it, every record and event.</summary>
        public const ulong Design19OnModel94TetherHash = 0x43A71BFD49CA95B9UL;

        /// <summary>The tether golden with p7b-airframe design 3g's level on model 92's line (the wake-level branch's pin before it
        /// merged model 93): the merged flight with the line before design 18 gives it, every record and event.</summary>
        public const ulong Design3gOnModel92TetherHash = 0x41698A8FFED15F7FUL;

        /// <summary>The tether golden with p7d-tether design 18 on model 90's own-wake law (the fiber branch's pin before it merged
        /// model 92): the merged flight with Propulsion.HoverWakeLaw gives it, every record and event.</summary>
        public const ulong Design18OnModel90TetherHash = 0x01ED5FCD190EEA61UL;

        /// <summary>The tether golden at model 92 (p7b-airframe design 3f's own wake, before p7d-tether design 18): the merged
        /// flight with the line before design 18 (FlightSetup.TetherBeforeDesign18, Model88Tether) gives it, every record and event
        /// (GoldenFlightTests.WithTheLineBeforeDesign18TheTetherGoldenIsModel92s).</summary>
        public const ulong Model92TetherHash = 0xAC3394DD75D81F71UL;

        /// <summary>The tether golden at model 88, which models 84–88 kept until p7d-tether design 18 (the lip's point-contact law,
        /// μ_l 0.45, the light peel): the flight with the known-wrong capstan lip (FlightSetup.TetherBeforeDesign18) on models 74–88's
        /// μ and peel band (Model88Tether) gives it, every record and event.</summary>
        public const ulong Model88TetherHash = 0xF74FECF3FEF4F329UL;

        /// <summary>The tether golden at model 79, which models 80–84 kept until w3-farmland-ground 2.4: the flight with the
        /// sliding trail (FlightSetup.TetherSlidingTrail) gives it, every record and event.</summary>
        public const ulong Model79TetherHash = 0x0CF4962A5D6DB24AUL;

        /// <summary>The tether golden at model 64 (the body over the fountain and D01's canister), which the flight with the
        /// known-wrong 0-force hold keeps (FlightSetup.TetherZeroForceHold: GoldenFlightTests.WithoutTheCoulombHoldEachGoldenIsModel64s).</summary>
        public const ulong Model64TetherHash = 0xDA2557EE178F70F6UL;

        /// <summary>The tether golden at model 62 (the line held between the drone's parts, on 59), which the flight on model 63's
        /// drone.json through the body without the skid's frame keeps over model 57's 2944 bytes (GoldenFlightTests.
        /// WithoutTheCoulombHoldEachGoldenIsModel59s).</summary>
        public const ulong Model62TetherHash = 0xF29F8C067CE666F1UL;

        /// <summary>The tether golden at model 61 (the drone's body over the fountain, on 59), which the flight without the skid's
        /// frame over model 57's 2944 bytes keeps (GoldenFlightTests.WithoutTheBodysBlockingEachGoldenIsModel59s).</summary>
        public const ulong Model61TetherHash = 0xA4500FA43C5CE196UL;

        /// <summary>The tether golden of p7d-tether 1.8 (model 56) on model 50's 2816 bytes, which the flight without the props
        /// at rest keeps (ContactSpec.BladeRest off: GoldenFlightTests.WithoutARestingPropEachGoldenIsModel56s).</summary>
        public const ulong Model56TetherHash = 0x12767492AE1705BCUL;

        /// <summary>The tether golden at model 55 (1.7's pin, kept by the integration), which the flight without 1.8's cuts keeps
        /// (p7d-tether 1.8, FlightSetup.TetherWithoutCuts: GoldenFlightTests.WithoutTheCutsEachGoldenIsModel55s).</summary>
        public const ulong Model55TetherHash = 0xCD7C8022C0A85391UL;

        /// <summary>The tether golden of p7d-tether 1.7 (model 53), which model 55 kept: the flight with the fiber's contacts over
        /// model 50's 2816 bytes with the props at rest on or off (GoldenFlightTests.WithoutARestingPropEachGoldenIsModel55s) and
        /// with the hanging give on or off (WithoutTheHangingGiveEachGoldenIsModel53s). Model 50's (Model50TetherHash, with the
        /// other model 50 pins) is the flight without the fiber's contacts over those bytes (FiberContactTests.
        /// WithoutTheFiberContactsEachGoldenIsModel50s).</summary>
        public const ulong Model53TetherHash = 0xCD7C8022C0A85391UL;

        /// <summary>The tether golden of p7f-damage 1.3b (model 52) on the 2944-byte record, which the flight without the fiber's
        /// contacts keeps over those bytes (Model57Layout, since model 58's bells block; GoldenFlightTests.
        /// WithoutTheFiberContactsAndTheHangingGiveEachGoldenIsModel52s).</summary>
        public const ulong Model52TetherHash = 0x053EF845C2E62E3FUL;

        /// <summary>The physics integration 2 with the tip slide and the fountain (model 48), its audits against the parents'
        /// tether pins: the line's model 46 (TetherHash at model 46, design 4's field), which the contact flight with the line on
        /// design 4's air keeps over 2784 bytes, and p7d-tether 1.6b's model 47 (its fountain on model 44), which the same flight
        /// with the fountain on model 26's legs keeps over 2392 bytes (OnModel26sLegsEachGoldenIsModel47s). The tip slide's model
        /// 45 kept model 40's pins, as 42 and 44 did: on model 26's legs and design 4's air every golden is Model44's
        /// (OnModel26sLegsEachGoldenIsModel44s). Since model 50 (the legs' lever on the line) the parents' own tether pins: model
        /// 48's (TetherHash at model 48, the fountain on 46), which the flight with the lever off keeps over 2784 bytes
        /// (GoldenFlightTests.WithoutTheLeverEachGoldenIsModel48s), and p7g-legs 1.4's model 49 (the lever on 46), which the flight
        /// on design 4's air keeps over the whole 2816 bytes (WithoutTheFountainEachGoldenIsModel49s); on design 4's air with the
        /// lever off it is model 46's (Model46TetherHash) over 2784.</summary>
        public const ulong Model47TetherHash = 0x58966ACA34ED8ED2UL, Model48TetherHash = 0x6A5EB8044CD5F1E2UL,
            Model49TetherHash = 0x080BCB2E19873507UL;

        // 1.7 (QA's review-base finding 3): first recorded with ModelVersion 6. Its checks fail the known-wrong steps (each a
        // temporary edit, reverted): turning at the start's rate (no midpoint passes) gains 9.0e-4 of the energy in 10 s;
        // leaving out the momentum's transport into the new axes (QA's experiment) loses 16 % of the momentum, and the
        // body rate never wanders.
        // Model 7: 0xE3178EE7FF322698. p7b-airframe 1.1 (ModelVersion 8): the 1328-byte record, the rotors' angles zero (no
        // propulsion); over model 7's layout the hash is model 7's (the kept test). Model 8: 0xF7E0F587B45FA098.
        // p7b-airframe 1.2 (ModelVersion 9): the 1400-byte record, the rings' bytes zero (no propulsion); over model 8's
        // layout the hash is model 8's (the kept test). Model 9: 0x50541A5726F695D8.
        // p7b-airframe 1.3 (ModelVersion 10): the 1496-byte record, the surfaces' and the wash's bytes zero (no propulsion);
        // over model 9's layout the hash is model 9's (the kept test). Model 10–12: 0x58EF4F6AE8D111D8. p7b-airframe 1.4
        // (ModelVersion 13): the 1656-byte record, the modes' bytes zero (no propulsion, no modes); over model 12's layout the
        // hash is model 12's (the kept test). Model 13: 0xB371E06FF28075D8. D-050 (ModelVersion 14): D-050's L4 body (4.832 kg;
        // roll 0.0479, pitch 0.0508, yaw 0.0599 kg·m²; I_yz −7.9e-5) moves it from step 1; model 13's file gives model 13's
        // hash (the audit). Its checks: the momentum within 1.4e-12, the energy 2.9e-12, the parabola 5.1e-11 m, the rate
        // wandering 5.18 rad/s.
        // Model 14: 0x26CDDB5EDB155896. The electronics fit (ModelVersion 15): the L4 body with the bottle on the upper plate
        // (4.832 kg; roll 0.0445, pitch 0.0474, yaw 0.0599 kg·m²; I_yz −6.5e-5) moves it from step 1; model 14's fit gives
        // model 14's hash (the kept test). Its checks: the momentum within 7.1e-13, the energy 1.4e-12, the parabola
        // 5.1e-11 m, the rate wandering 5.55 rad/s.
        // Model 15 on unity/main: 0xFB841727FADDC7A7. p7c-wind merged with unity/main (ModelVersion 17): the 1808-byte record,
        // p7c-wind's bytes zero but the camera's air (the free body's own motion at the lens); over main's 1656 bytes it is
        // model 15's (the kept test), and models 13's and 14's on their files. It has no air: model 18 keeps it.
        // Model 17–19: 0x2A0283BBFE59FD84. p7b-airframe 1.3d (ModelVersion 21): the 1872-byte record, the wake's bytes zero (no
        // propulsion); over model 19's 1808 bytes it is model 19's pin (the kept test), and models 13's to 15's on their files.
        // On p7b-airframe--micro, D-064 (ModelVersion 23): the record's 32 wake bytes, zero (no rotors), 0xDB5DEEA6285B6184; over
        // model 19's 1808 bytes it is model 19's (the kept test).
        // Model 24: the 1904-byte record, the interference's and the own wake's bytes zero (no propulsion): over the first 1872
        // bytes the rotor-wake branch's pin, over the micro branch's 1840 its pin (the kept test), over 1808 model 19's (the kept
        // test).
        // Model 22 on p7b-airframe--power: 0x2A0283BBFE59FD84. D-066 (ModelVersion 23): the L4 body is the lighter packs' and electronics' (4.742 kg);
        // momentum within 1.7e-12, energy 3.5e-12, the CoM 5.1e-11 m from its parabola, the rate wandering 5.46 rad/s.
        // Model 25: 0x6712A54D0FDA7F84. The power merge (ModelVersion 26): D-066's lighter L4 body (4.742 kg) on the 1904-byte
        // record, the interference's and the own wake's bytes zero: on model 22's drone model 25's pin (the kept test), over
        // 1808 bytes the power branch's 0x95E56C6BB49BB744 (the kept test); momentum within 1.7e-12, energy 3.5e-12, the CoM
        // 5.1e-11 m from its parabola, the rate wandering 5.46 rad/s, the power branch's numbers.
        // Model 31 (p7d-tether 1.6): re-recorded on the 2008-byte record, the fiber's block zero; over model 28's 1904 bytes
        // it is model 28's pin, Model28TumbleHash, bit for bit (the kept test). Betaflight's yaw I (ModelVersion 36): it has no
        // rotors and keeps its hash.
        // On p7f-damage (off model 26), model 29: 0xBCBD33E6B6A94844. p7f-damage 1.3 (ModelVersion 35): the 2288-byte record, the strikes' bytes zero (no contacts);
        // over model 29's 1904 bytes model 29's pin (the kept test), its checks unchanged.
        // Model 38: 0x3FD62A50B3AF6C84 (the line), model 35: 0x9931AD0B7F279044 (p7f-damage). The physics integration 2 with
        // p7f-damage (ModelVersion 40): the 2392-byte record, the fiber's and the strikes' blocks zero (no rotors, no contacts);
        // over the line's 2008 bytes model 38's pin and over p7f's record model 35's (both kept tests), its checks unchanged.
        // On p7g-legs (off model 26), model 26: 0xBCBD33E6B6A94844. p7g-legs 1.1 (ModelVersion 37): the L4 body with the plastic legs (4.735 kg; roll
        // 0.0436, pitch 0.0466, yaw 0.0590 kg·m²): on model 26's legs model 26's pin (the kept test); 8.9 mm and 0.20° from
        // model 26's end at 10 s; momentum within 1.4e-12, energy 2.7e-12, the CoM 5.1e-11 m from its parabola, the rate
        // wandering 5.49 rad/s (5.46).
        // Model 37: 0x5FBFA89AF2217693. p7g-legs 1.2 (ModelVersion 39): the 2072-byte record, the legs' bytes zero (no contacts):
        // over 1904 bytes model 37's pin (the kept test); its checks as before.
        // Model 39: 0x7F9A35ED00445E73. p7g-legs 1.3 (ModelVersion 41): the 2296-byte record; over model 39's 2072 bytes model
        // 39's pin (the kept test); its checks as before.
        // Model 44: 0x4C96AAB4C5453484 (the line), model 41: 0xA6914F6702FE98F3 (p7g-legs). The physics integration 2 with
        // p7g-legs (ModelVersion 46): the 2784-byte record on p7g's L4 body (4.7354 kg), the fiber's, strikes' and legs' blocks
        // zero (no rotors, no contacts); on model 26's legs over 2392 bytes model 44's pin, over p7g's record model 41's (both
        // kept tests); its checks as p7g's (momentum 1.4e-12, energy 2.7e-12, the CoM 5.1e-11 m from its parabola, wandering
        // 5.493 rad/s).
        // Model 46: 0x24B0961BC802C1D3. p7g-legs 1.4 (ModelVersion 49): re-recorded on the 2816-byte record (the legs' lean after model 46's 2784
        // bytes). Audited: over model 46's 2784 bytes it is model 46's pin bit for bit, every record and event, the lean zero on every
        // record (it touches nothing; the kept test WithoutTheLeverEachGoldenIsModel48s, flightbench --golden).
        // Model 50 (the legs' lever on the line) keeps it: no line, no carve (WithoutTheFountainEachGoldenIsModel49s).
        // Model 50: 0xE798498661DECB53. p7f-damage 1.3b (ModelVersion 52): re-recorded on the 2944-byte record (the resting blades' block
        // after model 50's 2816 bytes). Audited: over its first 2816 bytes model 50's pin, every record and event, with the props at
        // rest on and off, the block zero on every record (GoldenFlightTests.WithoutARestingPropEachGoldenIsModel50s): no prop rests
        // on anything in it.
        // Model 58 (p7f-damage 1.5, the motors' bells): re-recorded on the 3040-byte record (the bells' block after 2944). Audited
        // case by case: over its first 2944 bytes model 57's pin (Model57TumbleHash), every record and event, with the bells on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel57s): no motor's band touches anything in it.
        // Model 63 (the physics integration 2 with the bells, 58 merged onto 60): model 58's pin, kept. Audited case by case: over
        // model 57's 2944 bytes model 60's pin (its 57's), every record and event, with the bells on and off, the block zero
        // (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel60s); without the skid's frame and the cuts model 58's pin over the
        // whole record (WithoutTheFrameAndTheCutsEachGoldenIsModel58s).
        // Model 64 (the body over the fountain and D01's canister): re-recorded. Audited case by case: on model 63's drone.json (the
        // old coil, Model63Drone; the line out of the old rear cap, Model63Tether) with the fountain through the body it is model
        // 63's pin (Model63TumbleHash), every record and event (GoldenFlightTests.OnTheOldCoilEachGoldenIsModel63s, flightbench
        // --golden), so the canister is the whole move. The free body's new inertia and product of inertia: its checks hold (momentum within 1.6e-13, energy 3.4e-13, the
        // parabola 5.1e-11 m, the rate wandering 4.41 rad/s), 0.24 m and 14.9° from 63's end.
        // Model 66 (p7f-damage 1.6, the shafts and the bearings): re-recorded on the 3168-byte record (the shafts' block after 3040).
        // Audited case by case: over its first 3040 bytes model 63's pin (Model63TumbleHash), every record and event, with the shafts on and
        // off, the block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel63s): no shaft passes its yield and
        // no bearing its static rating in it.
        // Model 68 (the physics integration 2 with the shafts, 66 merged onto 65): re-recorded on the 3168-byte record. Audited case
        // by case: over its first 3040 bytes model 65's pin (Model65TumbleHash), every record and event, with the shafts on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel65s): no shaft passes its yield and no bearing
        // its static rating on the canister either; on model 63's drone through the body, with the 0-force hold and no blade root, model
        // 66's pin over the whole record (OnModel63sDroneEachGoldenIsModel66s).
        // Model 70 (p7f-damage 1.6b, the motors' heat and dirt, on 68): re-recorded on the 3360-byte record. Audited case by case: without
        // the heat's block over its first 3168 bytes model 68's pin (Model68TumbleHash), every record and event (GoldenFlightTests.
        // WithoutTheHeatEachGoldenIsModel68s): the tumble flies no rotor, so its 192 zero bytes are its whole move.
        // Model 72 (p7f-damage 1.6's losses: the arms in their plane, the gyro's range): re-recorded on the 3344-byte record. Audited
        // case by case (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel68s): with the clean sensors model 68's pin over its 3168
        // bytes, every record and event, the arms' block zero on every record; with them the flight moves not at all (no rotors): model 68's records with the zero block appended.
        // Model 73: 0x5431D1EB9A8701D7. Model 72: 0xB4B9AFE7B9B45D17.
        // Model 75 (the physics integration 2 with the losses, 72 merged onto 73): re-recorded on the 3536-byte record. Audited
        // case by case: with the clean sensors over its first 3360 bytes model 73's pin (Model73TumbleHash), every record and
        // event, the arms' block zero (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel77s); with airmode on and the heat off,
        // over model 68's 3168 bytes and the arms' block, model 72's pin (Model72TumbleHash; WithAirmodeAndWithoutTheHeatEachGoldenIsModel72s).
        // It flies no rotor and no controller: model 73's records with the arms' 176 zero bytes appended, and over 72's bytes 72's pin.
        // w17-four-legs 1.3 (the four legs on their tips, photo W's aluminium legs in printed sockets): re-recorded once; was model 105's 0x2BDEED11E769F217 (Model105TumbleHash, kept with the skids' fixture and the switch, OnTheSkidsEachGoldenIsModel105s). It moves by the L4 body's inertia without the skids and with the aluminium legs.
        // Model 112 (w24-flight-fixes 1.2, the canister's hang): re-recorded once; was model 111's 0x9237C13383FB46FE. The mass build alone
        // (it touches nothing and flies no rotor; with drone.json as before 1.2 it is 111's pin on #339's code): the CoM from (0, -14.22,
        // 5.21) to (0, -13.83, 0) mm, I_xx 0.047485 to 0.046556, I_yy 0.058166 to 0.057679, I_zz 0.043962 to 0.043520 kg·m², I_yz +1.37 to
        // -0.55 g·m²; momentum within 1.0e-12, energy within 2.1e-12, the CoM 5.0e-11 m off its parabola, the body rate wandering 5.62 rad/s.
        // Model 113 (w26-pid-wobble 1.2, the board's gyro): re-recorded once; was model 112's 0x735EF99CDBB3989E (Model112TumbleHash). It
        // must not move, and does not: it has no propulsion, so no controller and no sensor (no stream opened); over model 112's 3536 bytes
        // it is 112's pin, every record, and the format-74 record's 72 bytes of the loop's terms are zero in each of its 10 000 records.
        // The pin moves by those hashed zeros alone; the checks are 112's to the digit.
        // Model 121 (w27-pilot-flight 1.3d part 1, D-174: the class's plant on three blades, the HQ MacroQuad 10x5x3's tables, its
        // 23.3 g props and 8.0e-5 kg·m² rotor, 0.096 ohm): re-recorded once, on model 119's line before model 120's sockets' friction; was model 119's 0x346A4B995FC2537E (Model119TumbleHash: with model 119's
        // plant, GoldenFlights.WithModel119sPlant, the flight is that pin, every record and event, so the plant is the whole move:
        // GoldenFlightTests.WithModel119sPlantEachGoldenIsModel119s). It flies no rotor: the body's four props 16 to 23.3 g (the mass
        // build; the tumble has them, the switch puts back 16 g) move its inertia; momentum within 9.7e-13, energy within 1.9e-12, the
        // CoM 5.0e-11 m off its parabola, the body rate wandering 5.699 rad/s against 5.62.
        // Model 120's friction flies no leg here: on its line this pin and model 119's hold, with the plant and with WithModel119sPlant.
        public const ulong TumbleHash = 0xE6371B241EB68F24UL, Model119TumbleHash = 0x346A4B995FC2537EUL;
        public const int TumbleSteps = 10000;

        // 1.6b: first recorded with ModelVersion 7, on the test range's content RangeContent (MapWorld.ContentHash, query
        // version 2): a change of the map or its assets moves the content hash first, so an audit tells the world's change
        // from the physics'. Model 7: 0x778DD7ED57A37F62 on content 0xD6DE238216CEB4B9. The merge with p7b-airframe
        // (ModelVersion 16): the content moves by physics_materials.json's new carbon_composite row alone (every worldbench
        // query hash unchanged); the flight by D-050's drone, the airframe's effects (FlyContact's five) and the seam rule.
        // Audited (the kept test): every mechanism off on 1.6b's drone.json over 1.6b's layout, without the seam rule (a
        // temporary edit) it is model 7's bit for bit, with it 0x613987892649445F.
        // Model 16: 0x292C0858705902B6. The merge with unity/main (ModelVersion 19, p7c-wind's field at model 18): re-recorded
        // on the 1808-byte record (p7c-wind's 152 bytes at 1296) in the Calm field with p7c-wind 1.6's derived rotor drag
        // (0.044), on the same content. Audited against the range branch: with main's tuned drag (0.25), over the range
        // branch's 1656 bytes, in still air it is model 16's still-air flight bit for bit, every record and event
        // (0xDC85BA160EB0415C, a kept test until model 22), and in a steady 5 m/s from 270° model 16's 0x156C9858A7790315 with the
        // record's wind slot written as model 16's stand-in carried it, 0 (a temporary check). Against unity/main the stub's
        // goldens and audits keep main's model 18 pins: 1.6b's laws change no flight on the floor. At model 19 the Calm field
        // blew nothing here: SampleGround reports Hole over S04 and the field took a hole as sheltered (WindField.Begin), so the
        // flight was the same in still air and in Windy's field, bit for bit (a check). It moved from model 16's by the
        // stand-in's Calm air, which blew over the hole, the derived drag and the record: 5 impacts, no crash, at rest
        // 19.15 mm into the straw on 18 pairs (model 16: 21.98 mm on 17). Model 19: 0xE4B13EDD65CFF0B2.
        // Model 20 (the wind over a hole, FlightWorld.SoilUnder): re-recorded on the same content and query version 4, where
        // the Calm field now blows over S04 from the straw mat's top: 5 impacts, no crash, at rest 21.19 mm into the straw on
        // 19 pairs. Audited: with the old rule (the hole's −∞ taken as sheltered, a temporary switch) it is model 19's pin bit
        // for bit, so the wind over the hole is the whole change; in still air it is model 16's (0xDC85BA160EB0415C, the
        // kept test), and Calm and still air now differ. Read from the first soil shape alone (the mat's soil box, 0.125 m
        // under the plane's height, a known-wrong) it was 0xCE9BEF5615932EFB, 7 impacts, 0.233 m up on 21 pairs.
        // Model 20: 0x7A21A5FA04DD30E0. The merge with p7c-wind--d060 (ModelVersion 21: D-060's class-4 z0 and σ_u/U, the
        // turbulence to 0.5 m): re-recorded on the same content and query version 4, where the Calm field over S04 now
        // carries D-060's profile and turbulence: 5 impacts, no crash, at rest 19.10 mm into the straw on 18 pairs. Audited
        // against both parents (temporary switches, reverted): with z0 0.03 m, σ_u/U 0.135 and the 1 m cut every golden is
        // the range branch's model 20 (range 0x7A21A5FA04DD30E0, powered 0xFE81E38EFCBD2F4E, contact 0x1152D64875230761,
        // rain 0xE5D4C472F6CA12D2); with 19's rule over a hole the stub's goldens are p7c-wind--d060's pins and the range
        // flight is model 19's 0xE4B13EDD65CFF0B2, so the change is D-060's field blowing over the hole, nothing else.
        // Model 21: 0x10A035F9F29042CC. The merge with p7c-wind--map-wakes (ModelVersion 22): re-recorded in the map's own
        // Calm wind (WindSetup.ForMap, the player's: the obstacles' wakes and the belt's canopy) on the same content: 4
        // impacts, no crash, at rest 19.09 mm into the straw on 18 pairs. Audited: in WindSetup.Of(Calm), the open field
        // the golden flew before, it is model 21's pin bit for bit (a check before the switch), and in still air model 16's
        // (the kept test); flown twice, the same bits with the wake grid's worker.
        // Model 22: 0x80C73DBA130C6903. The physics integration (ModelVersion 24): re-recorded in the map's own Calm wind
        // (WindSetup.ForMap, kept) on the same content with the interference and D-064 in its setup: 3 impacts (4), no crash,
        // at rest on 19 pairs (18), 0.6 mm deeper in the straw. Audited (temporary switches, reverted): with the interference
        // alone (D-064's sources off, the wash on model 19's numbers, the stream at wake.rotor) it is the rotor-wake merge's
        // 0x818AFC9F9B03EFA3, with neither model 22's pin bit for bit, and on main's drag in still air over the range branch's
        // 1656 bytes model 16's 0xDC85BA160EB0415C (a kept test until model 22: D-064's wash has no switch). Without the
        // interference it is 0x64DBB622DE602158 (no parent flew D-064 on the range). It moves from step 10 against that flight
        // and from step 9 against model 22's, and keeps its course: within 1.0 mm and 0.10° of the first, 34 mm and 3.3° of
        // the second (step 8624, the held bounce over the straw).
        // Model 22 on p6-flight-core--landing: 0x80C73DBA130C6903. 1.6c's stick spring on the slip (ModelVersion 23, D-067):
        // with the old anchor at the contact point (a temporary edit, reverted) it is model 22's pin bit for bit; with the new,
        // 0x7BD729C0B5F2DFD4 on the same content: 5 impacts (4), no crash, at rest 21.24 mm into the straw on 19 pairs (19.09
        // mm on 18), 1.0 mm aside: the straw's boxes are compliant, so its pairs press and slip more than the plane's. There
        // the still-air audit against model 16 (main's drag over the range branch's 1656 bytes, a kept test on that branch)
        // read 0xF19A1EDCA011C4D2 with the new spring: 5 impacts, no crash, at rest 19.11 mm into the straw on 18 pairs
        // (19.17 mm), 2.7 mm aside; model 16's 0xDC85BA160EB0415C with the old anchor.
        // Model 24: 0xAF27BC78A59ECD98. The landing's merge (ModelVersion 25): re-recorded in the map's own Calm wind
        // (WindSetup.ForMap, kept) on the same content with 1.6c's stick spring under the interference and D-064: 3 impacts
        // (3), no crash, at rest 19.53 mm into the straw on 20 pairs (19.66 mm on 19). Audited (temporary edits, reverted):
        // with the stick anchor at the contact point it is model 24's pin bit for bit; without the interference and D-064's
        // sources, over the first 1808 bytes, the landing branch's 0x7BD729C0B5F2DFD4; with neither model 22's pin, and in
        // still air on main's drag over the range branch's 1656 bytes the landing's 0xF19A1EDCA011C4D2 and, with the old
        // anchor, model 16's 0xDC85BA160EB0415C. Without the interference it reads 0x1E7B91861E59753F (0x64DBB622DE602158
        // with the old anchor; no parent flew D-064 on the range). It moves from step 3 against model 24 and from step 9
        // against the landing's, and keeps its course: at rest 1.6 mm and 17.6 mm aside, within 1.8 mm and 0.30° of model
        // 24's path, 35 mm and 4.2° of the landing's (step 8625, the held bounce over the straw).
        // Model 22 on p7b-airframe--power: 0x80C73DBA130C6903. D-066 (ModelVersion 23), audited as the powered flight: it keeps its course, 4 impacts,
        // no crash, at rest on 18 pairs at 0.2342 m against 0.2339, within 1 mm.
        // Model 25: 0x0D5350CB2E68C6B8. The power merge (ModelVersion 26), in WindSetup.ForMap's Calm (kept): re-recorded with
        // D-066's drone: 4 impacts, no crash, at rest 20.69 mm into the straw on 21 pairs (model 25: 19.53 on 20; the power
        // branch: 18.82 on 18). Audited as the contact flight: model 25's pin on model 22's drone (the kept test), the power
        // branch's 0xFBAC3E4D67B45ACD under the temporary edits over 1808 bytes. It moves from step 1 and step 3 and keeps its
        // course: at rest 6.9 mm and 24 mm from their resting places, within 114 mm and 3.1° of model 25's path and 34 mm and
        // 3.5° of the power branch's (the held bounce over the straw).
        // Model 26: 0xC79B60F487AEB8B6, carried to model 32 (1.10's soil and 1.13's rain act on no layer, and the golden flies
        // without surfaces.json). p7a-ground 1.12 (ModelVersion 33): re-recorded with the layers' area laws on the same
        // content: the mat meets each half-skid at 3.03 × the reference foot's 490 N/m, so the drone settles 9 mm into the
        // straw at the start and moves from step 2; 4 impacts (4), no crash, at rest 8.74 mm into the straw on 8 pairs
        // (20.69 mm on 21: the leg tubes' ends no longer reach the mat), rolled 0.10° (−1.34°), 52 mm from model 32's resting
        // place and within 65 mm of its path. Audited: without the area laws (WithoutTheAreaLaws) it is model 32's pin bit
        // for bit, every record and event, and in Rain with surfaces.json 1.13's 0x20B0DB29D33AD18E (the kept test
        // WithoutTheAreaLawsTheRangeGoldenIsModel32s): neither reaches a layer's stroke and the seam's facing test changes
        // nothing there, so the area law is the whole move. That Rain flight now rests rolled −0.15° (17.6°) as
        // 0x4AB00DBB3EA1721E.
        // Model 31 on p7d-tether (1.6; 0xE29C5993A913A2B6): re-recorded on the 2008-byte record, the fiber's block zero; over model 28's 1904 bytes
        // it is model 28's pin, Model28RangeHash, bit for bit (the kept test).
        // Model 33 on p7a-ground: 0xCA3CC415DC86A197 (above).
        // The physics integration 2 (ModelVersion 34): the ground's layers on the line's 2008-byte record. Audited against each
        // parent with the other side off: over model 28's 1904 bytes it is p7a-ground's model 33 pin, every record and event,
        // the fiber's block zero (OverModel28sRecordEachGoldenIsModel33s); without the layers' area laws p7d-tether's model 31
        // pin over the whole record (WithoutTheGroundTheGoldenFlightsAreModel31s) and model 32's over 1904 bytes, dry and in
        // Rain with surfaces.json (WithoutTheAreaLawsTheRangeGoldenIsModel32s); with the map's cuts dropped from
        // WindSetup.ForMap (the cavity off) the same bits, as it never enters a cut's opening (WithoutTheCutsTheRangeGoldenIsTheSame);
        // and with the physics line's series DetMath.Atan2 back (a temporary edit, reverted) the same bits. So it is model 33's
        // flight step for step, and against p7d-tether's the area laws' move above.
        // Model 34: 0x1547C72C382DC357. Betaflight's yaw I (ModelVersion 36), audited as the contact flight: on model 34's yaw I
        // it is model 34's pin (the kept test), and without the map's cuts the same bits as with them. It moves from step 10
        // and keeps its course: within 1.3 mm and 0.19° of model 34's path, 4 impacts, at rest at the same 0.2443 m on 8 pairs,
        // 0.4 mm aside.
        // Model 36: 0x81A48D5C4B5E54DA. The buried face (ModelVersion 38, ContactModel.Buried): re-recorded on the same content.
        // On S04's overlapping tiles a skid or support sunk into one tile lay inside a neighbour's side face, and model 36 took
        // that face for a contact. It moves from step 41 (the settle into the straw) and keeps its course: 3 impacts (4), no
        // crash, at rest 8.74 mm into the straw on 8 pairs (8.68 mm on 8), rolled 0.08° (0.09°), 1.0 mm from model 36's
        // resting place, within 24.8 mm and 1.44° of its path (the drift of its liftoff off the mat at step 168, where model
        // 36's buried side faces pushed the skids sideways as they lifted; largest at step 1974, 1.27 m up in the climb).
        // Audited: with the buried face off (a temporary edit, reverted) it is
        // model 36's pin bit for bit, every record and event, and so is every kept audit; without the area laws it is
        // unchanged (WithoutTheAreaLawsTheRangeGoldenIsModel32s: no layer, no buried face); the two kept audits flown with the
        // area laws move to Model33RangeOn38Hash and Model34RangeOn38Hash.
        // On p7f-damage (off model 26), model 26: 0xC79B60F487AEB8B6. p7f-damage 1.2 (ModelVersion 29), on the same content, audited as the contact flight (model
        // 26's pin under the kept test's switches). From step 9 the inertia alone (0x22B183936CE51C3E) moves it by at most 0.2 mm
        // and 0.04°; the pitch alone (0xA86D6A2518B1F903) by 22.0 mm and 0.43° (step 8915, the held bounce over the straw); both by
        // 22.2 mm and 0.45°. It keeps its course: 3 impacts (4), no crash, at
        // rest 0.2326 m up on 21 pairs (0.2323), 0.6 mm from model 26's resting place.
        // Model 29: 0x8F038B8AAEC425E7. p7f-damage 1.3 (ModelVersion 35), on the same content: re-recorded on the 2288-byte record,
        // the strikes' bytes zero: no disc cuts the straw or the soil (0 passes; the props stand 0.25 m over the skids), so over model
        // 29's 1904 bytes it is model 29's pin, every record and event, the strikes on or off (the kept test); 3 impacts, no crash,
        // at rest 0.2326 m up on 21 pairs, as model 29.
        // Model 38: 0x5133425038BAA44E (the line), model 35: 0x00CBE79581238DE7 (p7f-damage). The physics integration 2 with
        // p7f-damage (ModelVersion 40), on the same content: p7f's blades over the straw's area laws and buried face. Audited
        // against each parent with the other side off (both kept tests): without props.blade, over 2008 bytes, model 38's pin,
        // every record and event, the strikes' block zero; without the layers' area laws on model 34's yaw I, over p7f's
        // record, model 35's, the fiber's block zero; without the map's cuts the same bits (WithoutTheCutsTheRangeGoldenIsTheSame),
        // and with the strikes off the same bits (no disc cuts the straw or the soil, 0 passes: the props stand 0.25 m over the
        // skids). It moves from step 9 against the line's (the blades' pitch draws; the inertia alone leaves it 0.2 mm from it)
        // and keeps its course: 3 impacts as the line's, no crash, at rest 8.83 mm into the straw on 8 pairs (8.74 on 8),
        // rolled 0.03° (0.08°), 4.2 mm from the line's resting place, within 23.2 mm and 0.51° of its path (the held bounce
        // over the straw). Against p7f's it moves from step 2 (the area laws; the yaw I alone leaves it 0.4 mm apart): within
        // 58.4 mm and 2.8° of its path, at rest on 8 pairs against 21, 49.5 mm from its resting place.
        // On p7g-legs (off model 26), model 26: 0xC79B60F487AEB8B6. p7g-legs 1.1 (ModelVersion 37), on the same content: re-recorded with the plastic legs.
        // Audited as the contact flight (model 26's pin on model 26's legs, the kept test): it moves from step 1 and keeps its
        // course: 5 impacts against 4, no crash, at rest 0.2319 m up on S04's straw against 0.2323 (0.4 mm deeper), 1.1 mm
        // from model 26's resting place and within 0.50° of its attitude.
        // Model 37: 0x89E6F89885BD7282. p7g-legs 1.2 (ModelVersion 39), on the same content: re-recorded with the legs' side give
        // and their law. Audited as the contact flight (model 37's pin without them over 1904 bytes, the kept test): it moves from
        // step 3 and keeps its course: 4 impacts against 5, no crash, at rest 0.2338 m up on S04's straw against 0.2319 (19.2 mm
        // into the straw) on 18 pairs (21), 18.2 mm from model 37's resting place, within 21 mm and 4.6° of its path; every leg
        // intact.
        // Model 39: 0xDCC264386AF9748F. p7g-legs 1.3 (ModelVersion 41), on the same content: re-recorded as the contact flight.
        // Audited as it (model 37's pin without the legs' law over 1904 bytes, the kept test): it moves from step 3 and keeps its
        // course: 4 impacts (4), no crash, at rest 0.2338 m up on 18 pairs (the same), 18.4 mm from model 37's resting place
        // (39: 18.2) and 2.55° from its attitude; every leg intact.
        // Model 44: 0xF6BBC45EC751E45F (the line), model 41: 0x1FB746560EDFD45A (p7g-legs). The physics integration 2 with
        // p7g-legs (ModelVersion 46), on the same content: p7g's legs on S04's straw's area laws and buried face. Audited
        // against each parent with the other side off (both kept tests), and without the map's cuts the same bits
        // (WithoutTheCutsTheRangeGoldenIsTheSame); with the strikes off the same bits (0 passes), and with the law off the
        // line's 2392 bytes the same. On p7g's legs without their side give (WithModel37Legs) it leaves the line's from step 1,
        // and the side give moves it from step 3, by at most 13.2 mm and 0.67°. It keeps its course: 3 impacts as the line's, no
        // crash, at rest 7.89 mm into the straw on 8 pairs (the line's 8.83 on 8), 16.4 mm from the line's resting place, within
        // 23.6 mm and 0.75° of its path; against p7g's (the straw without its area law, 4 impacts on 18 pairs) 21.7 mm from its
        // rest. Every leg intact.
        // Model 46: 0x5CB64C5900F44C2B. p7g-legs 1.4 (ModelVersion 49): re-recorded with the lever on the 2816-byte record. Audited: with
        // the lever off model 46's pin over its 2784 bytes, every record and event, the lean zero (WithoutTheLeverEachGoldenIsModel48s).
        // With it, it moves from step 3 and keeps its course: within 1.3 mm and 0.10° of model 46's path, 3 impacts, at rest 0.2451 m up as
        // 46's on 8 pairs in S04's straw, 0.6 mm from 46's rest; the largest lean 4.7 mm; every leg intact.
        // Model 50 (the legs' lever on the line) keeps it: no line and no disc in the soil (0 blade passes; the tip slide off, the
        // same bits), and with the lever off it is model 48's, which kept model 46's (WithoutTheLeverEachGoldenIsModel48s).
        // Model 50: 0xBADF8E0897A61D92. p7f-damage 1.3b (ModelVersion 52): re-recorded on the 2944-byte record (the resting blades' block
        // after model 50's 2816 bytes). Audited: over its first 2816 bytes model 50's pin, every record and event, with the props at
        // rest on and off, the block zero on every record (GoldenFlightTests.WithoutARestingPropEachGoldenIsModel50s): no prop rests
        // on anything in it.
        // The skid's frame fore and aft (ModelVersion 54, off model 51's 0xBADF8E0897A61D92, on the 2816-byte record): re-recorded
        // as 0x0C2F2D66883FFDE0 (Model54RangeHash). Audited: without
        // it model 51's pin, every record and event (model 54's WithoutTheFrameEachGoldenIsModel51s; since 60 WithoutTheHangingGiveEachGoldenIsModel50s). With it, it moves from step 3 and keeps
        // its course: within 7.5 mm and 0.13° of model 51's path, 3 impacts, at rest 0.2451 m up as 51's on 8 pairs in S04's
        // straw, 6.3 mm from 51's rest; the largest lean 4.7 mm; every leg intact.
        // Model 59: 0x05FA9D844690C592 (52's, kept through 55, 57 and 59). The physics integration 2 with the skid's frame
        // (ModelVersion 60, 54 merged onto 59): re-recorded, audited as the contact
        // flight (WithoutTheFrameEachGoldenIsModel59s, WithoutTheCutsTheRestAndTheFiberContactsEachGoldenIsModel54s): 54's flight,
        // from step 3, within 7.52 mm and 0.130° of model 59's path, 3 impacts, at rest 0.2451 m up as 59's on 8 pairs in S04's
        // straw, 6.30 mm from 59's rest; the largest lean 4.72 mm (4.66); every leg intact.
        // Model 58 (p7f-damage 1.5, the motors' bells): re-recorded on the 3040-byte record (the bells' block after 2944). Audited
        // case by case: over its first 2944 bytes model 57's pin (Model57RangeHash), every record and event, with the bells on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel57s): no motor's band touches anything in it.
        // Model 63 (the physics integration 2 with the bells, 58 merged onto 60): re-recorded on the 3040-byte record, 60's flight
        // and the bells' zero block. Audited case by case: over model 57's 2944 bytes model 60's pin (Model60RangeHash), every record
        // and event, with the bells on and off, the block zero on every record (GoldenFlightTests.WithoutTheBellsEachGoldenIsModel60s):
        // no motor's band touches anything in it; without the skid's frame model 58's pin (Model58RangeHash) over the whole record
        // (WithoutTheFrameAndTheCutsEachGoldenIsModel58s).
        // Model 64 (the body over the fountain and D01's canister): re-recorded. Audited case by case: on model 63's drone.json (the
        // old coil, Model63Drone; the line out of the old rear cap, Model63Tether) with the fountain through the body it is model
        // 63's pin (Model63RangeHash), every record and event (GoldenFlightTests.OnTheOldCoilEachGoldenIsModel63s, flightbench
        // --golden), so the canister is the whole move. It leaves 63's path at step 2 and keeps its course: 4 impacts against 3, at rest in S04's straw on 8 pairs, 8.0 mm and
        // 0.12° from 63's rest, sunk 7.82 mm; the legs' side sway 5.15 mm/s at 12 s (3.87 on the old coil: TheRangeGoldenFlightIsPinned).
        // Model 66 (p7f-damage 1.6, the shafts and the bearings): re-recorded on the 3168-byte record (the shafts' block after 3040).
        // Audited case by case: over its first 3040 bytes model 63's pin (Model63RangeHash), every record and event, with the shafts on and
        // off, the block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel63s): no shaft passes its yield and
        // no bearing its static rating in it.
        // Model 68 (the physics integration 2 with the shafts, 66 merged onto 65): re-recorded on the 3168-byte record. Audited case
        // by case: over its first 3040 bytes model 65's pin (Model65RangeHash), every record and event, with the shafts on and off, the
        // block zero on every record (GoldenFlightTests.WithoutTheShaftsEachGoldenIsModel65s): no shaft passes its yield and no bearing
        // its static rating on the canister either; on model 63's drone through the body, with the 0-force hold and no blade root, model
        // 66's pin over the whole record (OnModel63sDroneEachGoldenIsModel66s).
        // Model 70 (p7f-damage 1.6b, the motors' heat and dirt, on 68): re-recorded on the 3360-byte record. Audited case by case: without
        // the heat (ContactSpec.MotorHeat off) over its first 3168 bytes model 68's pin (Model68RangeHash), every record and event, the heat's block
        // zero on every record (GoldenFlightTests.WithoutTheHeatEachGoldenIsModel68s); with it every record moves from the first powered
        // step (the windings take their current's I²R at once).
        // Model 70: 0x19A3439000A1E46C.
        // Model 65: 0xC58CD318318B665F. Model 69 (D-086: no airmode, FcSettings.Default's): re-recorded on 65. Audited case by case:
        // with airmode on it is model 65's pin, every record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel65s,
        // flightbench --golden), so airmode is the whole move. It leaves 65's path at step 9 and keeps its course: at most 5.8
        // mm and 0.70° apart, 3 impacts against 4, at rest in S04's straw on 8 pairs, 1.7 mm from 65's rest.
        // Model 73 (the physics integration 2 with D-086's controller, 69 merged onto 70): re-recorded. Audited case by case: with airmode on it is model 70's pin (Model70RangeHash), every
        // record and event (GoldenFlightTests.WithAirmodeEachGoldenIsModel70s, flightbench --golden), so the controller is the
        // whole move against 70; without airmode, the heat off, over model 63's 3040 bytes it is model 69's (Model69RangeHash;
        // WithAirmodeEachGoldenIsModel65s), so the heat is the whole move against 69. It leaves 70's path at step 9 and keeps its course: at most 4.4 mm and
        // 0.38° apart, 4 impacts as 70's, at rest in S04's straw on 8 pairs, 2.3 mm from 70's rest.
        // Model 72 (p7f-damage 1.6's losses: the arms in their plane, the gyro's range): re-recorded on the 3344-byte record. Audited
        // case by case (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel68s): with the clean sensors model 68's pin over its 3168
        // bytes, every record and event, the arms' block zero on every record; with them the flight moves from step 9 (twist at most 0.047°, arm load 0.0014, the gyro's peak 58.5 °/s), the same 4 impacts, at rest 0.2452 m up on 8 pairs.
        // Model 73: 0x89C0E49CE8BBAA43. Model 72: 0xC6B3FFB9461F5871.
        // Model 75 (the physics integration 2 with the losses, 72 merged onto 73): re-recorded on the 3536-byte record. Audited
        // case by case: with the clean sensors over its first 3360 bytes model 73's pin (Model73RangeHash), every record and
        // event, the arms' block zero (GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel77s); with airmode on and the heat off,
        // over model 68's 3168 bytes and the arms' block, model 72's pin (Model72RangeHash; WithAirmodeAndWithoutTheHeatEachGoldenIsModel72s).
        // Against 73 from step 3, within 0.05 mm and 0.004°, 4 impacts as 73's, at rest 0.2452 m up on 8 pairs; against 72 at most 16.6 mm and 0.61°, at rest 2.1 mm apart.
        // Model 75: 0x83DA30D19B802F9F.
        // Model 76 (D-087, the edgewise flow's thrust and torque): re-recorded on 75's record. Audited case by case: without
        // the edgewise flow (RotorFlappingSpec.EdgewiseThrust off) model 75's pin (Model75RangeHash), every record and event
        // (GoldenFlightTests.WithoutTheEdgewiseFlowEachGoldenIsModel75s). With it the flight moves from step 9; at most 7.0 mm and
        // 0.17° apart, 3 impacts against 4, at rest 0.2452 m up on 8 pairs, 1.4 mm from 75's rest.
        // Model 88 (w7-farmland-wind 1.2, the wake grid's version 2): re-recorded. Audited case by case: with the wake grid's
        // version 1 model 76's pin (Model76RangeHash), every record and event (GoldenFlightTests.WithVersion1WakesTheRangeGoldenIsModel76s);
        // every kept audit of an older model flies version 1 (GoldenFlights.Wakes). With version 2 the flight moves from step 176; at
        // most 1.7 mm and 0.02° apart, 4 impacts against 3, at rest 0.2452 m up on 8 pairs, 0.9 mm from 76's rest.
        // Model 76: 0xAF745CC52447E017.
        // p7b-airframe design 3f: re-recorded (model 90's own-wake law: model 90's pin); from step 10, at most 3.2 mm and 0.07°, 4 impacts as
        // before, at rest 0.9 mm from 90's end.
        // p7b-airframe design 3g (model 94): re-recorded (model 92's level: model 93's pin); from step 10, at most 34.9 mm and 0.40°, 3 impacts
        // against 4 (one light touch no longer happens), at rest 10.1 mm from 93's end.
        // p7b-airframe design 3h: re-recorded (model 94's clipped branch: model 94's pin); from step 9, at most 4.9 mm and 0.07°, the same 3 impacts, at rest 0.7 mm from 94's end.
        // p7c-wind design 16: re-recorded (the one-scale field: model 98's pin, 0x1DE9E944CF5F3D89); the same records for the first 174
        // steps, then at most 23.7 mm and 0.55° apart in the map's Calm, the largest body rate 53 °/s against 30, 4 impacts against 3
        // (one more light touch on the straw), at rest 0.2452 m up on 8 pairs, 8.6 mm from 98's end.
        // w17-four-legs 1.3 (the four legs on their tips, photo W's aluminium legs in printed sockets): re-recorded once; was model 105's 0xDD454936B339DBE3 (Model105RangeHash, kept with the skids' fixture and the switch, OnTheSkidsEachGoldenIsModel105s). It moves by the four legs' tips on S04's straw and soil, and the mass.
        // Model 112 moved it, and the pin is held at model 111's (tools/simtests/known-red.txt) for the capsule-carry fix: on 8d12d47e it is
        // 0x8D0D6E817EA1CE40. The canister moves it from step 2 (0xE23D6094C5E2FFAE alone: at most 44 mm and 3.0° apart, 4 impacts against
        // 6), #339's capsule carry by depth (58533438) from step 9171 (at most 9.1 mm and 1.18°); the tip's shaft damping changes no bit. Its
        // at-rest check fails as on 111: 16.3 mm/s at 12 s (15.5 on 111).
        // Model 113 (w26-pid-wobble 1.2, the board's gyro) moved it again, and the pin stays held at model 111's: model 113's flight is
        // 0xFF2E6AC731C5E329, model 112's (Model112RangeHash, kept over 3536 bytes on model 112's gyro) 0x8D0D6E817EA1CE40. Audited case by
        // case: the reading by the noise from step 0 (0.045 °/s RMS standing), the pose from step 8, the first command; under 1 mm through
        // the climb, hover and let-down (0.77 mm and 0.004° at 9 s); the cut throttle drops both onto S04's straw, where they touch 1 mm
        // apart at 9.2 s and the landing parts them: 112's bounces back onto its four tips (0.2075 m up, 4 pairs, still 16.3 mm/s at 12 s),
        // 113's settles 29.7 mm deeper on 10 pairs (0.1778 m, sunk 56.2 mm, 0.218 mm/s), at most 59.2 mm (9.39 s) and 3.14° (10.05 s)
        // apart, 4 impacts each. That landing, not the reading, sets the size: without the noise it rests 0.1969 m up on 7 pairs, on the
        // ideal gyro 0.2023 m on 5 pairs after 5 impacts, and the noise alone parts two flights by 72 mm and 12° there, the window in which
        // #339's carry moved it at model 112 (from step 9171). With the board's gyro its at-rest check passes (0.218 mm/s), so
        // TheRangeGoldenFlightIsPinned fails on the held pin alone; the capsule-carry fix re-pins it from model 113's flight.
        // Model 116 (the w26 line's integration: w26-contact-step 1.14, 1.16 and 1.17 on the gyro's 113): re-pinned, was model 111's
        // 0xBAE1C52EA6391496 (held). Audited case by case, each move by its own switch on this build: with model 115's nearest face
        // (ContactSpec.LayerFace off) it is model 113's flight, Model113RangeHash, every record and event (the kept test
        // WithModel115sFaceTheRangeGoldenIsModel113s), so 1.14's pair table and 1.16's sockets move nothing here; with model 112's
        // gyro as well it is Model112RangeHash (OnModel112sGyroEachGoldenIsModel112s); and with model 111's carry too (58533438
        // reverted, a temporary edit, not kept) it is 0xE23D6094C5E2FFAE, the canister alone that model 112's audit found. So the
        // carry held since model 112 is the whole of the move not audited before (from step 9171, at most 9.1 mm and 1.18°), and
        // 1.14 kept it. The face (1.17) moves it from step 7741, the first dip into the straw at 0.225 m (25 nm, under 0.11 mm
        // until the landing at step 9166), then at most 61.0 mm (step 9371) and 3.96° (step 9286) from model 113's flight, the
        // ends 32.1 mm apart: no leg's tube presses a tile's far face, so it rests on its four tips 0.2074 m up (4 pairs, 4.41
        // mm/s at 12 s) where model 113's sank 29.7 mm deeper onto 10 pairs (0.218 mm/s), 4 impacts each. With the face the
        // board's gyro moves the landing by under 1 mm (0.82 mm and 0.12° against the flight on model 112's gyro) where model 113's
        // landing parted them by 59 mm.
        // Model 113: 0xFF2E6AC731C5E329 (Model113RangeHash). Model 111: 0xBAE1C52EA6391496.
        // Model 119 (w27-pilot-flight 1.5, the cascade): re-recorded once; was model 117's 0x2ACBDB4C4B45216E
        // (Model117RangeHash: with WindSetup.Gaussian the flight is that pin, every record and event). Audited in
        // GoldenFlightTests.WithModel117sAirEachGoldenIsModel117s: in the map's Calm the records are model 117's for 250 steps; at most
        // 11.9 mm and 1.04° apart, the largest body rate 51 °/s against 50; the same 4 impacts, at rest 0.2074 m up on its four tips (4
        // pairs, 4.45 mm/s at 12 s, sunk 26.57 mm into the straw), 9.7 mm from model 117's end.
        // Model 121 (w27-pilot-flight 1.3d part 1, D-174: the class's plant on three blades, the HQ MacroQuad 10x5x3's tables, its
        // 23.3 g props and 8.0e-5 kg·m² rotor, 0.096 ohm): re-recorded once, on model 119's line before model 120's sockets' friction; was model 119's 0xC77AB19B9DEA02A6 (Model119RangeHash: with model 119's
        // plant, GoldenFlights.WithModel119sPlant, the flight is that pin, every record and event, so the plant is the whole move:
        // GoldenFlightTests.WithModel119sPlantEachGoldenIsModel119s). The records part from step 0: over 1.5-2.0 s the duty 40.61 % against 47.57, 6889 rpm against 8462,
        // the bus 32.1 A against 31.0, climbing 0.46 m/s against 0.30; at most 0.71 m and 3.87° apart, the largest body rate 110 °/s
        // against 51 (its landing on the straw); 4 impacts and 4 touching both, 0.2074 m up both, the ends 97.3 mm apart, sunk 26.55 mm
        // into the straw at 5.22 mm/s (the at-rest check's 12 s).
        // On model 120's line (the sockets' friction, its goldens held red until w26-contact-step 1.12 re-records them) the flight
        // reads 0xB0D74C09CD4474B9, and with model 119's plant 0x532C9A7718A560C7, the line's own run bit for bit; the plant's duty, rpm and
        // current over 1.5-2.0 s are the numbers above.
        // w26-contact-step 1.15 (D-163: a step that touches takes its contacts in four passes; model 123 since the merge onto the
        // abrasion's 122, flown on the plant's 121): re-recorded once on the cascade's 119 as 0xD37A01B48D2724AB, was model 119's
        // 0xC77AB19B9DEA02A6 (Model119RangeHash). There, with FlightSetup.ContactsInOnePass the flight was that pin, every record and
        // event, so the passes were the whole move: set down on its four tips, it parted from 119's flight at step 0, at most 0.84 mm (9.81
        // s) and 0.058° (9.20 s) apart, the same 4 impacts, at rest 0.2074 m up on its four tips (4 pairs, 4.50 mm/s at 12 s against 4.45),
        // 0.72 mm from 119's end. On the sockets' 120 (e5b117aa) the one pass flew that line's own run, 0x532C9A7718A560C7. On the plant's
        // 121 (2a3cbea9) the one pass is the line's own run, which the abrasion's 122 keeps (it moves no golden), Model121RangeHash, every
        // record and event (ContactPassesAuditTests.InOnePassEachGoldenIsModel121s): in passes 0x1710359EA6594CF8, parting at step 0 (set
        // down on its four tips), at most 1.23 mm (11.08 s) and 0.086° (10.65 s) apart, the same 4 impacts, 0.2072 m up on 4 pairs both
        // (36.97 mm/s at 12 s against 37.54), the ends 0.91 mm apart.
        // The pin stays the plant's, held red with 1.2's and the plant's until 1.12 re-records it.
        public const ulong RangeHash = 0x66E23AB7260FCDCBUL, Model121RangeHash = 0xB0D74C09CD4474B9UL, Model119RangeHash = 0xC77AB19B9DEA02A6UL, Model117RangeHash = 0x2ACBDB4C4B45216EUL, Model113RangeHash = 0xFF2E6AC731C5E329UL, Model98RangeHash = 0x1DE9E944CF5F3D89UL, Model90RangeHash = 0x9731F9263E4E25B1UL, Model92RangeHash = 0x10E64598977FA0CDUL, Model94RangeHash = 0x9A6EE9908AA9E2F0UL;

        /// <summary>Model 76's range golden, which models 76–86 kept (the pin before w7-farmland-wind 1.2's wake grid).</summary>
        public const ulong Model76RangeHash = 0xAF745CC52447E017UL;

        /// <summary>Model 32's range golden (the pin before p7a-ground 1.12) and its flight in Rain with surfaces.json (1.13's,
        /// rolled 17.6° on wet straw), which the flight without the layers' area laws keeps (WithoutTheAreaLaws). Since model 116
        /// the Rain flight on #339's carry (58533438, model 112), Model32RainRangeOn112Hash: with model 111's carry (58533438 reverted,
        /// a temporary edit, not kept) it is model 32's bit for bit, so the carry is its whole move (from step 9226, at most 30.6 mm
        /// and 8.86°, the ends 30.4 mm apart, 0.1897 m up on 27 pairs against 0.1922 on 22); dry the carry changes no bit.</summary>
        public const ulong Model32RangeHash = 0xC79B60F487AEB8B6UL, Model32RainRangeHash = 0x20B0DB29D33AD18EUL,
            Model32RainRangeOn112Hash = 0x8C54AFFC68926AFDUL;

        // D-081: S04's far layer (its base maps, mask maps, far slot and cross-fade in its metadata) moves the content from
        // 0x6114242E06475FB5 alone: every worldbench query hash is unchanged and physics reads none of it. With p7a-ground
        // 1.5's micro_elements beside it (S04's metadata names its sidecar; the strands bent once) it is 0xFBE06530579BCBC7:
        // every worldbench query hash, MicroDetailNear's included, and every flight golden unchanged; no flight reads them yet.
        // With p7d-tether 1.4's bending_stiffness_n_m2 in L03_medium's four wire records it is 0xF07BA3CC79D02169: every
        // worldbench query hash and the range flight unchanged; the loader reads none of it yet.
        public const ulong RangeContent = 0xF07BA3CC79D02169UL;
        public const int RangeSteps = 12000;

        /// <summary>Model 13's drone.json (D-043's layout, before D-050), a fixture: the kept audits of models 7–12 fly on it,
        /// those of models 7–11 with model 11's pack table on it.</summary>
        public const string Model13DronePath = "unity/Packages/com.fpv450.sim/Tests/Fixtures/drone-model13.json";

        /// <summary>The goldens at model 63 (the physics integration 2 with the bells), on the old coil, which model 63's drone.json
        /// keeps with its line leaving the rear cap (Model63Drone, Model63Tether) and the fountain through the body
        /// (FlightSetup.TetherFountainThroughBody): GoldenFlightTests.OnTheOldCoilEachGoldenIsModel63s. Every kept audit of an
        /// older model flies that drone since model 64, and its "the pins" checks are these.</summary>
        public const ulong Model63PoweredHash = 0xFCDD4AE45B2094A4UL, Model63RainPoweredHash = 0x4A34B87D8D3CB8A9UL,
            Model63ContactHash = 0x4D6E89806C9F0058UL, Model63RangeHash = 0xEFF887E0EA8DF960UL, Model63TetherHash = 0xCBB115FDD3A3A0C2UL,
            Model63TumbleHash = 0xA07B024ABF6C7DD3UL;

        /// <summary>The tether golden on model 63's drone with 61's blocking of the fountain by the drone's body: the merge of 61
        /// onto 63 before the canister (GoldenFlightTests.OnTheOldCoilEachGoldenIsModel63s).</summary>
        public const ulong Model63BodyTetherHash = 0xEF11D87EFFD6402BUL;

        /// <summary>Model 63's drone.json (the old coil beneath the frame), a fixture since model 64's canister (Model63Drone). Since
        /// model 68 with model 66's three internals per motor (shaft_modulus_pa, bell_mass_kg, bell_centre_height_m, which the loader
        /// requires): model 66's drone.json, the layout 63's.</summary>
        public const string Model63DronePath = "unity/Packages/com.fpv450.sim/Tests/Fixtures/drone-model63.json";

        /// <summary>Model 70's drone.json (D01's nozzle straight on its 15° canister), a fixture since model 74's bent nozzle (Model70Drone).</summary>
        public const string Model70DronePath = "unity/Packages/com.fpv450.sim/Tests/Fixtures/drone-model70.json";

        /// <summary>Model 11's pack table (drone.json's before p7b-airframe 1.5: one cell at charge 0, 0.1, …, 1, from 3.0 V),
        /// which the kept audits of models 7–11 fly on.</summary>
        public static readonly double[] Model11Ocv = { 3.00, 3.45, 3.55, 3.62, 3.67, 3.73, 3.81, 3.90, 3.98, 4.07, 4.20 };

        /// <summary>The spec with model 11's pack table on both packs. Pass a freshly parsed spec: it is changed in place.</summary>
        public static DroneSpec WithModel11Packs(DroneSpec spec)
        {
            for (int k = 0; k < spec.Packs.Length; k++) spec.Packs[k].Ocv = (double[])Model11Ocv.Clone();
            return spec;
        }

        /// <summary>The spec with model 14's fit (drone.json before the electronics were fitted between the plates): the
        /// electronics' box 0.005–0.045 m up, 17 mm over the upper plate, its capsule with it; the bottle on it at 0.087 m;
        /// the centre of pressure at −0.01 m. Pass a freshly parsed spec: it is changed in place.</summary>
        public static DroneSpec WithModel14Fit(DroneSpec spec)
        {
            int electronics = spec.PartIndex("electronics"), bottle = spec.Payload.Part;
            spec.Parts[electronics].Position.Y = 0.025;
            spec.Parts[electronics].Size.Y = 0.04;
            spec.Parts[bottle].Position.Y = 0.087;
            for (int i = 0; i < spec.Contacts.Shapes.Length; i++)
            {
                ref ContactShape s = ref spec.Contacts.Shapes[i];
                if (s.Part == electronics)
                {
                    s.A = new Double3(0, 0.025, -0.02);
                    s.B = new Double3(0, 0.025, 0.04);
                    s.Radius = 0.02;
                }
                else if (s.Part == bottle)
                {
                    s.A.Y = 0.087;
                    s.B.Y = 0.087;
                }
            }
            spec.Aero.BodyCenterOfPressure.Y = -0.01;
            return spec;
        }

        /// <summary>D-066's kept audit (GoldenFlightTests.OnModel22sDroneEachGoldenIsModel25s): on WithModel22Drone each golden
        /// flies the landing's merge's model 25 pins bit for bit, every record and event (on p7b-airframe--power, model 22's:
        /// 0xA1FF085091A019CD, 0xB10D9A860D4431C0, 0x8C1E6B066F143A67, 0x2A0283BBFE59FD84, 0x80C73DBA130C6903).</summary>
        public const ulong Model25PoweredHash = 0x67788361104F58BBUL, Model25RainPoweredHash = 0x4D876EF3F328F9ADUL,
            Model25ContactHash = 0x0F21FF2A28BA0E16UL, Model25TumbleHash = 0x6712A54D0FDA7F84UL, Model25RangeHash = 0x0D5350CB2E68C6B8UL;

        /// <summary>Model 25's range flight on #339's carry (58533438, model 112), which OnModel22sDroneEachGoldenIsModel25s keeps since
        /// model 116: with model 111's carry (58533438 reverted, a temporary edit, not kept) the flight is Model25RangeHash bit for bit,
        /// so the carry is its whole move: from step 9142, at most 0.17 mm and 0.048°, the ends 0.03 mm apart, the same 3 impacts.</summary>
        public const ulong Model25RangeOn112Hash = 0x4DA7F341C2742D77UL;

        /// <summary>p7f-damage 1.2's kept audit (GoldenFlightTests.WithThePitchOffAndTheRodsInertiaEachGoldenIsModel26s): with the
        /// blades' pitch draws off and the flapping's inertia at the rod, or without props.blade, each golden flies model 26's
        /// pins bit for bit, every record and event (the tumble has no rotors and keeps TumbleHash); and p7g-legs 1.1's
        /// (GoldenFlightTests.OnModel26sLegsEachGoldenIsModel26s): on WithModel26Legs each golden flies model 26's pins.</summary>
        public const ulong Model26PoweredHash = 0x53F1D10489702031UL, Model26RainPoweredHash = 0x53B90D4307BF1534UL,
            Model26ContactHash = 0xAAEA31DBFBB13710UL, Model26TumbleHash = 0xBCBD33E6B6A94844UL, Model26RangeHash = 0xC79B60F487AEB8B6UL;

        /// <summary>The audit against p7b-airframe--power (GoldenFlightTests.WithoutTheIntegrationTheGoldenFlightsAreThePowerBranchs):
        /// that branch's model 24 pins over model 19's 1808-byte record, which the powered, rain and tumble goldens flown on
        /// drone.json without the interference and D-064's sources keep bit for bit (they touch nothing, so 1.6c's spring and
        /// D-064's wash never act). Its contact and range pins, 0xAF0C71C9193B4326 and 0xFBAC3E4D67B45ACD, need D-064's wash and
        /// 1.6c's spring off too, temporary edits (ContactHash's and RangeHash's notes).</summary>
        public const ulong PowerPoweredHash = 0xCC20DE164C858267UL, PowerRainHash = 0xACF1742E51117659UL, PowerTumbleHash = 0x95E56C6BB49BB744UL;

        /// <summary>physics_materials.json's rows with every layer's area law dropped (p7a-ground 1.12's audit, model 33): each
        /// layer row read per part as its reference foot, as before 1.12. A flight that never reaches a layer's stroke steps on
        /// them as model 32's.</summary>
        public static MaterialRow[] WithoutTheAreaLaws()
        {
            MaterialRow[] rows = (MaterialRow[])ContactScenarios.RepositoryMaterials(out _).Clone();
            for (int i = 0; i < rows.Length; i++) rows[i].AreaLaw = AreaLaw.None;
            return rows;
        }

        /// <summary>The spec with model 26's legs (drone.json before p7g-legs 1.1): 10/8 mm CFRP legs and skids of 11 and 20 g,
        /// each leg's assumed 10 kN/m spring and its 45 N·s/m damper, and the leg shapes' 6600 N/m every way. Pass a freshly
        /// parsed spec: it is changed in place.</summary>
        public static DroneSpec WithModel26Legs(DroneSpec spec)
        {
            foreach (string name in new[] { "leg_rr", "leg_fr", "leg_rl", "leg_fl", "skid_right", "skid_left" })
            {
                ref DronePart p = ref spec.Parts[spec.PartIndex(name)];
                p.Mass = name.StartsWith("leg_", StringComparison.Ordinal) ? 0.011 : 0.020;
                p.Material = "carbon";
            }
            spec.Legs.Stiffness = 10000;
            spec.Legs.Damping = 45;
            WithModel37Legs(spec); // model 26 had no section, so no side give and no failure law
            for (int i = 0; i < spec.Contacts.Shapes.Length; i++)
            {
                ref ContactShape s = ref spec.Contacts.Shapes[i];
                bool leg = s.Role == ContactRole.Body && s.Name.StartsWith("leg_", StringComparison.Ordinal);
                if (leg) s.Stiffness = s.StiffnessUp = 6600;
                if (leg || s.Role == ContactRole.Support || s.Role == ContactRole.Skid) s.Material = "carbon_composite";
            }
            return spec;
        }

        /// <summary>p7g-legs 1.2's kept audit (GoldenFlightTests.WithoutTheFootsGiveEachGoldenIsModel37s): model 37's record, the
        /// record before the legs' state (2072 − 168 bytes), and its pins, which each golden flown without the legs' side give
        /// and their failure law (WithModel37Legs) keeps bit for bit.</summary>
        public const int Model37Layout = 1904;

        /// <summary>p7g-legs 1.3's kept audit (GoldenFlightTests.OverModel39sRecordTheFlightsThatTouchNothingAreModel39s): model
        /// 39's record, the record before the side give, jaws and folds (2296 − 224 bytes), and its pins. Since model 46 the legs'
        /// block follows the line's 2392 bytes, so its 2072 bytes are the first 1904 and then the legs' state: hashed with
        /// Model41Skip at Model28Layout, to this end.</summary>
        public const int Model39Layout = LogFormat.Model44StepSize + 168;
        public const ulong Model39PoweredHash = 0x4907E4D57EB9EB98UL, Model39RainPoweredHash = 0x5AE2CBA32972DD28UL,
            Model39ContactHash = 0xFCA3F1141457625CUL, Model39TumbleHash = 0x7F9A35ED00445E73UL, Model39RangeHash = 0xDCC264386AF9748FUL;
        public const ulong Model37PoweredHash = 0xCD0A523E1C9B94F8UL, Model37RainPoweredHash = 0x15C2A0EF0C503D48UL,
            Model37ContactHash = 0xA3B92A5D52CFE546UL, Model37TumbleHash = 0x5FBFA89AF2217693UL, Model37RangeHash = 0x89E6F89885BD7282UL;

        /// <summary>The spec without the legs' side give and their failure law (model 37's leg law: one spring along the
        /// contact's normal, the stick anchor alone across it): the legs block without its build, so BuildContacts sets neither.
        /// Pass a freshly parsed spec: it is changed in place.</summary>
        public static DroneSpec WithModel37Legs(DroneSpec spec)
        {
            spec.Legs.Tube = null;
            spec.Legs.Clamp = null;
            spec.Legs.TJoint = null;
            return spec;
        }

        /// <summary>The spec with model 22's drone (drone.json before D-066): the ESCs' assumed 40 A current limit, the
        /// motors' assumed 1.0 A no-load current, the packs at 0.92 kg and the electronics at 0.25 kg, on model 26's legs
        /// (WithModel26Legs: model 22's drone had them). Pass a freshly parsed spec: it is changed in place.</summary>
        public static DroneSpec WithModel22Drone(DroneSpec spec)
        {
            WithModel26Legs(spec);
            for (int i = 0; i < spec.Motors.Length; i++)
            {
                spec.Motors[i].EscCurrentLimit = 40;
                spec.Motors[i].NoLoadCurrent = 1.0;
            }
            foreach (DronePack pack in spec.Packs) spec.Parts[pack.Part].Mass = 0.92;
            spec.Parts[spec.PartIndex("electronics")].Mass = 0.25;
            return spec;
        }

        /// <summary>The spec with the trunk's ESC lag (drone.json's 5 ms before p7b-airframe 1.0) on every motor. Pass a
        /// freshly parsed spec: it is changed in place.</summary>
        public static DroneSpec WithTheTrunksEscLag(DroneSpec spec)
        {
            for (int i = 0; i < spec.Motors.Length; i++) spec.Motors[i].EscTau = 0.005;
            return spec;
        }

        /// <summary>unity/main's rotor in-plane drag, N per m/s at the reference speed (p7b-airframe 1.7: tuned so the model
        /// flies clip P's pitch at 13 m/s on D-050's silhouette), which p7c-wind 1.6's derived 0.044 replaces at the merge.</summary>
        public const string TunedHForce = "0.25";

        /// <summary>
        /// The drone with another rotor in-plane drag (drone.json's props.h_force_n_per_m_s, N per m/s at the reference speed):
        /// drone.json's text with the value replaced, for the merge's audit against unity/main's tuned 0.25.
        /// </summary>
        public static DroneSpec WithRotorDrag(string text, string hForce)
        {
            const string key = "\"h_force_n_per_m_s\": {\"value\": ";
            int at = text.IndexOf(key, System.StringComparison.Ordinal);
            if (at < 0) throw new System.InvalidOperationException("drone.json has no h_force_n_per_m_s");
            int from = at + key.Length, to = text.IndexOf(',', from);
            return DroneSpec.Parse(text.Substring(0, from) + hForce + text.Substring(to));
        }

        /// <summary>The throttle stick the powered golden cruises at, and has held as it begins (PoweredSetup).</summary>
        public const double PoweredThrottle = 0.47;

        /// <summary>The powered golden's setup: the repository's drone 300 m up over the floor in a Windy field, begun flying
        /// (FlightSetup.StartFlying, w27-pilot-flight 1.10) at the stick its script then holds, PoweredThrottle. Models to 129
        /// began it at rest and armed in free fall (Model127Start, PoweredStickFromRest).</summary>
        public static FlightSetup PoweredSetup(DroneSpec spec)
        {
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            return new FlightSetup
            {
                Seed = 0x450F,
                World = FlightWorld.Floor(),
                Mass = spec.BuildMass(spec.Nominal),
                Propulsion = spec.BuildPropulsion(),
                Aero = spec.BuildAero(),
                Wind = WindSetup.Of(WindLevel.Windy),
                CameraPosition = spec.CameraPosition,
                Contacts = spec.BuildContacts(spec.Nominal, materials, hash),
                Asymmetry = spec.BuildAsymmetry(),
                VortexRing = spec.BuildVortexRing(),
                GroundEffect = spec.BuildGroundEffect(),
                RotorWake = spec.BuildRotorWake(),
                Flapping = spec.BuildFlapping(),
                Interference = spec.BuildInterference(),
                Modes = spec.BuildModes(),
                StartPosition = new Double3(0, 300, 0),
                StartPackCharge = 0.9,
                StartFlying = true,
                StartThrottle = PoweredThrottle,
            };
        }

        /// <summary>The scripted pilot's sticks at step k, on a flight begun flying (PoweredSetup): armed from the first step, the
        /// start's throttle held for 2 s, then the manoeuvres.</summary>
        public static StickSample PoweredStick(int k)
        {
            StickSample s = PoweredStickFromRest(k);
            s.Arm = true;
            if (k < 1000) s.Throttle = PoweredThrottle;
            return s;
        }

        /// <summary>The start of every model to 129 (w27-pilot-flight 1.10; named for the model it was first kept from): the powered
        /// golden at rest 300 m up, which PoweredStickFromRest arms in free fall. Every golden flown over a record short of
        /// EscClockLayout begins so, and model 129's own with flying false (GoldenFlightTests.FromRestEachPoweredGoldenIsModel129s).</summary>
        public static void Model127Start(FlightSetup setup)
        {
            setup.StartFlying = false;
            setup.StartThrottle = double.NaN;
        }

        /// <summary>The scripted pilot's sticks at step k as models to 127 flew them, from rest: armed at 0.02 s, the throttle
        /// raised to PoweredThrottle from 0.1 s to 1 s, then the manoeuvres.</summary>
        public static StickSample PoweredStickFromRest(int k)
        {
            double t = k * FlightCore.Dt;
            var s = new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 20 };
            if (k < 1000) s.Throttle = 0.47 * DetMath.Max(0, t - 0.1) / 0.9;
            else s.Throttle = 0.47;
            if (k >= 2000 && k < 2500) s.Roll = 0.9575;
            if (k >= 2500 && k < 3000) s.Roll = -0.5;
            if (k >= 3000 && k < 3500) s.Pitch = 0.6;
            if (k >= 3500 && k < 4500) s.Yaw = 1;
            if (k >= 4500 && k < 5500) s.Throttle = 1;
            if (k >= 5500 && k < 6000) s.Throttle = 0;
            if (k >= 6000)
            {
                double phase = (k - 6000) % 1000 / 1000.0;
                s.Throttle = 0.5;
                s.Roll = phase < 0.5 ? 0.4 : -0.4;
                s.Pitch = phase < 0.25 || phase >= 0.75 ? -0.2 : 0.2;
            }
            return s;
        }

        /// <summary>Flies the powered golden flight; returns its hash, with the core's last state for a report. With
        /// skipAt and skipBytes the hash leaves out each record's bytes from skipAt on, skipBytes of them (a parent model's
        /// layout, for an audit), and with layout it covers each record's first layout bytes only (a parent's shorter record: by
        /// default model 112's, on its gyro, Model112Gyro; LogFormat.StepSize flies the current model over the whole record);
        /// wake false flies it without the rotors' wakes (p7b-airframe 1.3d); onRecord sees each step's record before it is
        /// hashed (an audit's step-by-step comparison). flying: begun flying (PoweredSetup) or from rest (Model127Start); by default
        /// from EscClockLayout on, the current record, and from rest over every shorter one, so each kept audit keeps its start.</summary>
        public static ulong FlyPowered(DroneSpec spec, out FlightCore core, int skipAt = Model112Layout, int skipBytes = 0, bool contacts = true,
            bool asymmetry = true, bool ring = true, bool ground = true, bool flapping = true, bool modes = true, WindSetup? wind = null,
            Action<byte[]> onRecord = null, RainLevel rain = RainLevel.Sunny, bool interference = true, bool wake = true, bool motors = true,
            int layout = Model112Layout, bool yawI = true, Action<FlightSetup> edit = null, bool? heat = null, bool airmode = false, bool? edgewise = null,
            bool? ownWake = null, bool? wakeLevel = null, bool? descentBranch = null, bool? hull = null, bool? heightScaled = null, bool storm = false,
            bool? onePass = null, bool? flying = null)
        {
            FlightSetup setup = PoweredSetup(spec);
            bool fromRest = !(flying ?? layout >= EscClockLayout);
            if (fromRest) Model127Start(setup);
            if (!interference) setup.Interference = null;
            if (wind != null) setup.Wind = wind.Value;
            setup.Rain = rain;
            // Model 109's rain, the rain alone on the chosen wind (w23-storm-and-rain design 2.8): the rain golden and every kept
            // audit of an older model fly it; storm flies the Severe thunderstorm's wind with its rain (the storm's own golden).
            setup.RainWithoutStorm = !storm;
            if (!modes) setup.Modes = null;
            if (!flapping) setup.Flapping = null;
            if (!contacts) setup.Contacts = null;
            if (!asymmetry) setup.Asymmetry = null;
            if (!ring) setup.VortexRing = null;
            if (!ground) setup.GroundEffect = null;
            WithoutD064(setup, wake, motors, yawI);
            Heat(setup, heat, layout);
            setup.Settings.airmode = airmode; // model 69 (D-086): off; every kept audit of an older model flies it on
            if (layout < Model112Layout) CleanSensors(setup);
            Model112Gyro(setup, layout);
            Model123Packs(setup, layout);
            Model124Esc(setup, layout);
            OnePass(setup, onePass, layout);
            Edgewise(setup, edgewise, layout, airmode);
            WakeLevel(setup, wakeLevel, ownWake, layout, airmode, edgewise == false);
            Scales(setup, heightScaled ?? descentBranch ?? wakeLevel ?? ownWake ?? (!airmode && edgewise != false && layout >= Model112Layout));
            Model117Air(setup, layout);
            Model119Plant(setup, layout);
            Model126Blade(setup, layout);
            Model124Sheet(setup, layout);
            Model130Carve(setup, layout);
            PlaneLatch(setup, layout);
            edit?.Invoke(setup);
            Hull(setup, hull);
            core = new FlightCore(setup);
            OwnWake(core, ownWake, layout, airmode, edgewise == false);
            DescentBranch(core, descentBranch, wakeLevel, ownWake, layout, airmode, edgewise == false);
            var record = new byte[LogFormat.StepSize];
            var e = new byte[LogFormat.EventSize];
            ulong hash = 0xCBF29CE484222325UL;
            for (int k = 0; k < PoweredSteps; k++)
            {
                StickSample stick = fromRest ? PoweredStickFromRest(k) : PoweredStick(k);
                core.Advance(stick);
                LogFormat.EncodeStep(record, core.State, stick, core.Trace);
                onRecord?.Invoke(record);
                hash = Fnv(hash, record, 0, skipAt < layout ? skipAt : layout);
                hash = Fnv(hash, record, skipAt + skipBytes, layout);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    LogFormat.EncodeEvent(e, core.State.Step, core.Events[i]);
                    hash = Fnv(hash, e, 0, e.Length);
                }
            }
            return hash;
        }

        /// <summary>
        /// tether.json as model 63 flew it, for a drone without the canister (Model63Drone): the line leaving the old coil's
        /// rear cap centre, (0, −0.053, −0.1), straight aft, (0, 0, −1), over the old 2 mm lip; every other row the file's
        /// (model 64 changed only these three: GoldenFlightTests.OnTheOldCoilEachGoldenIsModel63s).
        /// </summary>
        public static Tether.TetherTable Model63Tether(Tether.TetherTable table)
        {
            var rows = (Tether.TetherRow[])Model70Tether(table).Rows.Clone();
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].Name == "spool.exit_position_m") rows[i].Values = new[] { 0, -0.053, -0.1 };
                else if (rows[i].Name == "spool.exit_direction") rows[i].Values = new double[] { 0, 0, -1 };
                else if (rows[i].Name == "spool.lip_radius_m") rows[i].Values = new[] { 0.002 };
            }
            return new Tether.TetherTable(rows, table.ContentHash);
        }

        /// <summary>
        /// tether.json as models 64–70 flew it, for model 70's drone (Model70Drone, its nozzle straight on the canister's 15°): the
        /// line leaving its nozzle's tip, (0, −0.170081, −0.204958), aft and 15° down, over the 4 mm flared lip, the peel's rate law referred to
        /// 1 m/s; the hole's edge wears nothing (its radius 0, so no lead turns round it and the bore passes no angle free, and its
        /// k 0); every other row the file's (model 74 changed only these: GoldenFlightTests.WithTheOldExitAndPeelEachGoldenIsModel70s).
        /// </summary>
        public static Tether.TetherTable Model70Tether(Tether.TetherTable table)
        {
            var rows = (Tether.TetherRow[])Model88Tether(table).Rows.Clone();
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].Name == "spool.exit_position_m") rows[i].Values = new[] { 0, -0.170081, -0.204958 };
                else if (rows[i].Name == "spool.exit_direction") rows[i].Values = new[] { 0, -0.258819, -0.965926 };
                else if (rows[i].Name == "spool.lip_radius_m") rows[i].Values = new[] { 0.004 };
                else if (rows[i].Name == "spool.peel_reference_rate_m_s") rows[i].Values = new double[] { 1 };
                else if (rows[i].Name == "spool.lip_archard_wear_coefficient") rows[i].Values = new double[] { 0 };
                else if (rows[i].Name == "spool.mouth_radius_m") rows[i].Values = new double[] { 0 };
            }
            return new Tether.TetherTable(rows, table.ContentHash);
        }

        /// <summary>
        /// tether.json as models 74–88 flew it (before p7d-tether design 18): the lip's μ 0.3 (assumed then) and G₀ uniform over the
        /// published 2–10 g (the quantile [[0, 0.0196], [1, 0.0981]] draws the same bits as the band did); every other row the file's.
        /// With FlightSetup.TetherBeforeDesign18 it flies model 88's lip (GoldenFlightTests.WithTheLineBeforeDesign18TheTetherGoldenIsModel92s, with model 90's own wake too).
        /// </summary>
        public static Tether.TetherTable Model88Tether(Tether.TetherTable table)
        {
            var rows = (Tether.TetherRow[])table.Rows.Clone();
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].Name == "spool.lip_friction") rows[i].Values = new[] { 0.3 };
                else if (rows[i].Name == "spool.peel_energy_j_m") rows[i].Values = new[] { 0, 0.0196, 1, 0.0981 };
            }
            return new Tether.TetherTable(rows, table.ContentHash);
        }

        /// <summary>
        /// tether.json's peel band as models 89–103 drew it (p7d-tether design 18, before design 22): G₀ over the light pack's 0.01–2 g on
        /// half the flights and the conventional 2–10 g on the other half; every other row the file's (design 22 changed only this
        /// row). With it the tether golden is model 103's pin (GoldenFlightTests.WithTheOldPeelBandTheTetherGoldenIsModel103s).
        /// </summary>
        public static Tether.TetherTable Model103Peel(Tether.TetherTable table)
        {
            var rows = (Tether.TetherRow[])table.Rows.Clone();
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].Name == "spool.peel_energy_j_m") rows[i].Values = new[] { 0, 9.81e-5, 0.5, 0.0196, 1, 0.0981 };
            return new Tether.TetherTable(rows, table.ContentHash);
        }

        /// <summary>
        /// tether.json's coating as models up to 120 read it (before p7d-tether design 27): H 70.7 MPa, E 1 GPa and ν 0.4, all assumed
        /// then, where design 27 reads the published double-coated acrylate's 123 MPa, 2079 MPa and 0.44 (Padilla Michel et al. 2015,
        /// Table 3); every other row the file's. With FlightSetup.TetherBeforeDesign27 it flies model 120's line.
        /// </summary>
        public static Tether.TetherTable Model120Coating(Tether.TetherTable table)
        {
            var rows = (Tether.TetherRow[])table.Rows.Clone();
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].Name == "fiber.coating_hardness_pa") rows[i].Values = new[] { 7.07e7 };
                else if (rows[i].Name == "fiber.coating_modulus_pa") rows[i].Values = new[] { 1.0e9 };
                else if (rows[i].Name == "fiber.coating_poisson_ratio") rows[i].Values = new[] { 0.4 };
            }
            return new Tether.TetherTable(rows, table.ContentHash);
        }

        /// <summary>The tether table a drone flies: model 63's for model 63's drone (no housing), model 70's for model 70's (its
        /// nozzle straight on the canister's 15°: Model70Drone), model 110's exit for a drone on models 74–110's canister (SkidsDrone),
        /// else the file's.</summary>
        public static Tether.TetherTable TetherFor(DroneSpec spec, Tether.TetherTable table) =>
            spec.Coil.Housing < 0 ? Model63Tether(table) : OnModel70sNozzle(spec) ? Model70Tether(table)
            : OnModel110sNozzle(spec) ? Model110Tether(table) : table;

        /// <summary>
        /// tether.json as models 74–110 flew it, for a drone on their canister (15° rear-down, the nozzle bent 12.5° to 27.5°): the
        /// line leaving that nozzle's tip, (0, −0.184287, −0.199435); every other row the file's (w24-flight-fixes 1.2 hung the
        /// canister as photo W shows it and moved only this row: the direction stays 27.5° down).
        /// </summary>
        public static Tether.TetherTable Model110Tether(Tether.TetherTable table)
        {
            var rows = (Tether.TetherRow[])table.Rows.Clone();
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].Name == "spool.exit_position_m") rows[i].Values = new[] { 0, -0.184287, -0.199435 };
            return new Tether.TetherTable(rows, table.ContentHash);
        }

        /// <summary>Whether a drone's canister hangs as at models 74–110 (its coil_nozzle capsule's aft core end at y −0.178284;
        /// w24-flight-fixes 1.2's, on photo W's 7°, at −0.15095).</summary>
        public static bool OnModel110sNozzle(DroneSpec spec)
        {
            if (spec.Coil.Housing < 0 || spec.Contacts == null) return false;
            foreach (Contact.ContactShape s in spec.Contacts.Shapes)
                if (s.Name == "coil_nozzle") return DetMath.Abs(s.A.Y - -0.178284) < 1e-9;
            return false;
        }

        /// <summary>Whether a drone's nozzle runs straight on its canister's 15° as at models 64–70 (its coil_nozzle capsule's aft core
        /// end at y −0.166717; model 74's, bent to 27.5°, at −0.178284).</summary>
        public static bool OnModel70sNozzle(DroneSpec spec)
        {
            if (spec.Coil.Housing < 0 || spec.Contacts == null) return false;
            foreach (Contact.ContactShape s in spec.Contacts.Shapes)
                if (s.Name == "coil_nozzle") return DetMath.Abs(s.A.Y - -0.166717) < 1e-9;
            return false;
        }

        /// <summary>
        /// Flies the contact golden flight: legs on from the floor, the closed-loop pilot up to a metre for 4 s, then down
        /// at 0.5 m/s; with the skids 0.1 m up the sticks are held (roll, pitch and yaw centred) and the drone bounces; 1.5 s
        /// later the throttle is cut and it comes to rest. The floor's belt_bare is surfaces.json's soil (p7a-ground 1.10);
        /// soil false flies the rigid floor (model 26's flight); rain flies it in that rain (1.13's audit: the wet set, the
        /// rain's drops and film), on table if given. Returns its hash, with the core for a report.
        /// </summary>
        public static ulong FlyContact(DroneSpec spec, out FlightCore core, int skipAt = Model112Layout, int skipBytes = 0, bool asymmetry = true,
            bool ring = true, Action<FlightCore> after = null, bool ground = true, bool flapping = true, bool modes = true, WindSetup? wind = null,
            Action<byte[]> onRecord = null, bool interference = true, bool wake = true, bool motors = true, int layout = Model112Layout,
            bool soil = true, RainLevel rain = RainLevel.Sunny, SurfaceTable table = null, bool tether = false, bool yawI = true, Action<FlightSetup> edit = null,
            bool recirculation = true, bool fiberContacts = true, bool cuts = true, bool body = true, bool coulomb = true, bool? heat = null, bool airmode = false,
            bool? linearStep = null, bool? edgewise = null, bool? slidingTrail = null, bool? beforeDesign18 = null, bool? ownWake = null, bool? wakeLevel = null, bool? descentBranch = null,
            bool? wakeReach4R = null, bool? airlessTrail = null, bool? heightScaled = null, bool? beforeDesign21 = null, bool? peelBeforeDesign22 = null,
            bool? beforeDesign23 = null, bool? beforeDesign24 = null, bool? beforeDesign25 = null, bool? onePass = null)
        {
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong mh);
            ContactSpec contacts = spec.BuildContacts(spec.Nominal, materials, mh);
            double stand = ContactScenarios.Standing(contacts);
            FlightSetup setup = ContactScenarios.Setup(spec, materials, mh, true, new Double3(0, stand, 0));
            if (soil) setup.Contacts = spec.BuildContacts(spec.Nominal, materials, mh, table ?? SoilScenarios.Table()); // p7a-ground 1.10
            setup.Rain = rain;
            setup.RainWithoutStorm = true; // model 109's rain, the rain alone (w23-storm-and-rain design 2.8), as FlyPowered's
            setup.Wind = wind ?? WindSetup.Of(WindLevel.Calm);
            if (asymmetry) setup.Asymmetry = spec.BuildAsymmetry();
            if (ring) setup.VortexRing = spec.BuildVortexRing();
            if (ground) setup.GroundEffect = spec.BuildGroundEffect();
            if (flapping) setup.Flapping = spec.BuildFlapping();
            if (interference) setup.Interference = spec.BuildInterference();
            if (modes) setup.Modes = spec.BuildModes();
            setup.RotorWake = spec.BuildRotorWake();
            WithoutD064(setup, wake, motors, yawI);
            setup.Settings.airmode = airmode; // model 69 (D-086): off; every kept audit of an older model flies it on
            if (tether)
            {
                setup.Tether = Tether.TetherTable.Parse(System.IO.File.ReadAllText(ContactScenarios.RepositoryFile(Tether.TetherTable.RelativePath)));
                setup.Tether = TetherFor(spec, setup.Tether); // model 63's drone (Model63Drone): its rear cap's exit; model 70's (Model70Drone): its straight 15° nozzle
                setup.TetherCoilPart = spec.Coil.Part;
                setup.TetherSpoolMass = spec.Coil.SpoolMass;
                setup.TetherDesign4Air = !recirculation; // p7d-tether 1.6b: false flies design 4's field, models 31–44's line
                setup.TetherWithoutContacts = !fiberContacts; // p7d-tether 1.7: false flies the plane alone, models 31–50's line
                setup.TetherWithoutCuts = !cuts || !fiberContacts; // p7d-tether 1.8: false flies model 55's line (no cut, no link); a line without its contacts is older still
                setup.TetherFountainThroughBody = !body || !cuts || !fiberContacts; // model 61: false flies model 59's fountain; an older line is older still
                setup.TetherZeroForceHold = !coulomb; // p7d-tether 1.7's part slots (model 62): false flies model 59's chain (its 0-force hold, its safe pass)
                // Model 77: every model before it solved the line's step on its start's linearisation (FlightSetup.TetherLinearStep),
                // so every kept audit of one flies it: each flies Betaflight's airmode on (models before 69) or over an older record's
                // layout (69's own audit and older); linearStep says so outright.
                setup.TetherLinearStep = linearStep ?? (airmode || layout < Model112Layout);
                // w3-farmland-ground 2.4: every line before it slid on its trail (FlightSetup.TetherSlidingTrail), so every kept
                // audit flies it, each a flight other than the tether golden's own (an older model's drone, record, controller,
                // line or air, a known-wrong, or a part left out); slidingTrail says so outright.
                bool golden = skipAt >= Model112Layout && skipBytes == 0 && asymmetry && ring && ground && flapping && modes
                    && wind == null && interference && wake && motors && layout >= Model112Layout && soil && rain == RainLevel.Sunny
                    && table == null && yawI && edit == null && recirculation && fiberContacts && cuts && body && coulomb && heat != false
                    && !airmode && linearStep != true && edgewise != false && spec.Coil.Housing >= 0 && !OnModel70sNozzle(spec);
                setup.TetherSlidingTrail = slidingTrail ?? !golden;
                // p7d-tether design 18: every line before it met the hole's edge by the capstan (FlightSetup.TetherBeforeDesign18) on
                // models 74–88's μ and peel band (Model88Tether), so every kept audit flies both, the sliding trail's too; beforeDesign18
                // says so outright.
                setup.TetherBeforeDesign18 = beforeDesign18 ?? !(golden && slidingTrail != true && ownWake != false); // model 90's own wake is older than design 18
                if (setup.TetherBeforeDesign18) setup.Tether = Model88Tether(setup.Tether);
                // p7d-tether design 19: every line before it had the 4 R cut-off of the wash (FlightSetup.TetherWakeReach4R), so every
                // kept audit flies it (the line before design 18 implies it), model 92's own-wake level's and model 94's clipped descent
                // branch's too; wakeReach4R says so outright.
                setup.TetherWakeReach4R = wakeReach4R ?? !(golden && slidingTrail != true && ownWake != false && wakeLevel != false && descentBranch != false);
                // p7d-tether design 20: every line before it laid a trail that took no air but at its end (FlightSetup.
                // TetherAirlessTrail), so every kept audit flies it (the cut-off implies it), model 94's clipped descent branch's too;
                // airlessTrail says so outright.
                setup.TetherAirlessTrail = airlessTrail ?? !(golden && slidingTrail != true && ownWake != false && wakeLevel != false && descentBranch != false);
                // p7d-tether design 21: every line before it held its slots on their nodes alone, threw out any overlap a fresh slot
                // found, judged a wrap on its ends and wore by the slot's force (FlightSetup.TetherBeforeDesign21), so every kept
                // audit flies it (the airless trail implies it); beforeDesign21 says so outright.
                setup.TetherBeforeDesign21 = beforeDesign21 ?? !(golden && slidingTrail != true && ownWake != false && wakeLevel != false && descentBranch != false);
                // p7d-tether design 22: every line before it drew G₀ from models 89–103's band (Model103Peel), so every kept audit
                // flies it (every older line's switch implies it, as FiberLine.BeforeDesign21 reads them); the line before design 18
                // keeps models 74–88's band (Model88Tether); peelBeforeDesign22 says so outright.
                bool olderPeel = setup.TetherBeforeDesign21 || setup.TetherAirlessTrail || setup.TetherWakeReach4R || setup.TetherDesign4Air;
                if ((peelBeforeDesign22 ?? olderPeel) && !setup.TetherBeforeDesign18) setup.Tether = Model103Peel(setup.Tether);
                // p7d-tether design 23: every line before it kept an unconverged step's last solve (FlightSetup.TetherBeforeDesign23),
                // so every kept audit flies it (every older line's switch implies it, as FiberLine.BeforeDesign23 reads them, and so
                // does models 89–103's band); beforeDesign23 says so outright.
                setup.TetherBeforeDesign23 = beforeDesign23 ?? (peelBeforeDesign22 ?? olderPeel);
                // p7d-tether design 24: every line before it refused a contact node in a full chain, read the free air on a face and
                // let a slot hold the line along it without a press (FlightSetup.TetherFullChainRefuses, TetherFreeAirOnFaces,
                // TetherHoldWithoutPress), so every kept audit flies them (the unconverged step kept implies them, as FiberLine reads
                // them); beforeDesign24 says so outright.
                bool before24 = beforeDesign24 ?? setup.TetherBeforeDesign23;
                setup.TetherFullChainRefuses = before24;
                setup.TetherFreeAirOnFaces = before24;
                setup.TetherHoldWithoutPress = before24;
                // p7d-tether designs 25 and 26: every line before them met the hole's edge with its section's strength alone and cut at
                // a liftoff by its own mechanics alone (FlightSetup.TetherEdgeIntact, TetherLiftoffPhysical). Every flight with the line
                // gains the liftoff's two events under them, so every kept audit flies their known-wrongs and keeps its pin; only the
                // tether golden's own flight (TetherHash) says beforeDesign25: false.
                bool before25 = beforeDesign25 ?? true;
                setup.TetherEdgeIntact = before25;
                setup.TetherLiftoffPhysical = before25;
            }
            Heat(setup, heat, layout);
            if (layout < Model112Layout) CleanSensors(setup);
            Model112Gyro(setup, layout);
            Model123Packs(setup, layout);
            Model124Esc(setup, layout);
            OnePass(setup, onePass, layout);
            Edgewise(setup, edgewise, layout, airmode);
            WakeLevel(setup, wakeLevel, ownWake, layout, airmode, edgewise == false || linearStep == true || slidingTrail == true);
            // p7c-wind design 16: every kept audit of an older line flies the one-scale field too (an older trail, cut-off or exit).
            bool olderLine = airlessTrail == true || wakeReach4R == true || beforeDesign18 == true || slidingTrail == true || linearStep == true;
            Scales(setup, heightScaled ?? (olderLine ? false : descentBranch ?? wakeLevel ?? ownWake ?? (!airmode && edgewise != false && layout >= Model112Layout)));
            Model117Air(setup, layout);
            Model119Plant(setup, layout);
            Model126Blade(setup, layout);
            Model124Sheet(setup, layout);
            Model130Carve(setup, layout);
            PlaneLatch(setup, layout);
            edit?.Invoke(setup);
            core = new FlightCore(setup);
            OwnWake(core, ownWake, layout, airmode, edgewise == false || linearStep == true || slidingTrail == true);
            DescentBranch(core, descentBranch, wakeLevel, ownWake, layout, airmode, edgewise == false || linearStep == true || slidingTrail == true);
            var pilot = new SimPilot(core.Controller, new Double3(0, stand + 1, 0));
            var record = new byte[LogFormat.StepSize];
            var e = new byte[LogFormat.EventSize];
            ulong hash = 0xCBF29CE484222325UL;
            StickSample held = default;
            int holdAt = -1;
            for (int k = 0; k < ContactSteps; k++)
            {
                ref readonly FlightState s = ref core.State;
                StickSample stick;
                if (k < 16) stick = new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 8 };
                else if (holdAt < 0)
                {
                    if (k >= 4000) pilot.Target = new Double3(0, stand + 1 - 0.5 * (k - 4000) * FlightCore.Dt, 0);
                    stick = pilot.Sticks(core, k * FlightCore.StepUs);
                    if (k >= 4000 && s.Position.Y - stand < 0.1)
                    {
                        holdAt = k;
                        held = stick;
                        held.Roll = held.Pitch = held.Yaw = 0;
                    }
                }
                else
                {
                    stick = held;
                    stick.HostUs = k * FlightCore.StepUs;
                    if (k - holdAt >= 1500) stick.Throttle = 0;
                }
                core.Advance(stick);
                after?.Invoke(core);
                LogFormat.EncodeStep(record, core.State, stick, core.Trace);
                onRecord?.Invoke(record);
                hash = Fnv(hash, record, 0, skipAt < layout ? skipAt : layout);
                hash = Fnv(hash, record, skipAt + skipBytes, layout);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    LogFormat.EncodeEvent(e, core.State.Step, core.Events[i]);
                    hash = Fnv(hash, e, 0, e.Length);
                }
            }
            return hash;
        }

        /// <summary>
        /// Flies the test range's contact golden (1.6b, D-044): FlyContact's flight on S04 #707's straw mat, where
        /// SampleGround reports Hole and the mat's straw boxes (490 N/m at the reference foot, 3.03 × that under a half-skid by
        /// its area since 1.12, over the patch's soil) are all the ground: legs on,
        /// settling into the straw, the closed-loop pilot up to a metre for 4 s, then down at 0.5 m/s; with the skids 0.1 m
        /// over the straw the sticks are held (roll, pitch and yaw centred) and the mat takes the bounce; 1.5 s later the
        /// throttle is cut and it settles into the straw again. In the map's own Calm wind (WindSetup.ForMap since model 22,
        /// as the player flies it: the obstacles' wakes and the belt's canopy; over the hole from the mat's top since model
        /// 20), the field disposed at the end (its wake grid's worker), with the airframe's effects on as FlyContact's (its toggles, its parent layout's skip and its air, for an audit; onRecord sees each
        /// step's record before it is hashed). rain and table fly it in that rain with surfaces.json (1.13's audit of wet
        /// straw); materials, physics_materials.json's rows edited (1.12's known-wrong straw without its area law). Returns its
        /// hash, with the core for a report.
        /// </summary>
        public static ulong FlyRange(DroneSpec spec, out FlightCore core, int skipAt = Model112Layout, int skipBytes = 0, bool asymmetry = true,
            bool ring = true, bool ground = true, bool flapping = true, bool modes = true, WindSetup? wind = null, Action<byte[]> onRecord = null,
            bool interference = true, bool wake = true, bool motors = true, int layout = Model112Layout, RainLevel rain = RainLevel.Sunny,
            SurfaceTable table = null, MaterialRow[] materials = null, bool yawI = true, Action<FlightSetup> edit = null, bool? heat = null, bool airmode = false, bool? edgewise = null,
            bool? wakes2 = null, bool? ownWake = null, bool? wakeLevel = null, bool? descentBranch = null, bool? heightScaled = null,
            Action<FlightCore> observe = null, bool? onePass = null)
        {
            materials ??= ContactScenarios.RepositoryMaterials(out _);
            ContactScenarios.RepositoryMaterials(out ulong mh);
            ContactSpec contacts = spec.BuildContacts(spec.Nominal, materials, mh);
            double stand = ContactScenarios.Standing(contacts);
            Double3 foot = RangeScenarios.Straw;
            FlightSetup setup = ContactScenarios.Setup(spec, materials, mh, true, foot + new Double3(0, stand, 0));
            if (table != null) setup.Contacts = spec.BuildContacts(spec.Nominal, materials, mh, table); // 1.13's audit: wet straw needs the table
            setup.Rain = rain;
            setup.RainWithoutStorm = true; // model 109's rain, the rain alone (w23-storm-and-rain design 2.8), as FlyPowered's
            setup.World = new FlightWorld(RangeScenarios.World);
            setup.Wind = wind ?? WindSetup.ForMap(RangeScenarios.World, WindLevel.Calm);
            Wakes(setup, wakes2, layout, airmode);
            if (asymmetry) setup.Asymmetry = spec.BuildAsymmetry();
            if (ring) setup.VortexRing = spec.BuildVortexRing();
            if (ground) setup.GroundEffect = spec.BuildGroundEffect();
            if (flapping) setup.Flapping = spec.BuildFlapping();
            if (interference) setup.Interference = spec.BuildInterference();
            if (modes) setup.Modes = spec.BuildModes();
            setup.RotorWake = spec.BuildRotorWake();
            WithoutD064(setup, wake, motors, yawI);
            Heat(setup, heat, layout);
            setup.Settings.airmode = airmode; // model 69 (D-086): off; every kept audit of an older model flies it on
            if (layout < Model112Layout) CleanSensors(setup);
            Model112Gyro(setup, layout);
            Model123Packs(setup, layout);
            Model124Esc(setup, layout);
            OnePass(setup, onePass, layout);
            Edgewise(setup, edgewise, layout, airmode);
            WakeLevel(setup, wakeLevel, ownWake, layout, airmode, edgewise == false);
            Scales(setup, heightScaled ?? (wakes2 == false ? false : descentBranch ?? wakeLevel ?? ownWake ?? (!airmode && edgewise != false && layout >= Model112Layout)));
            Model117Air(setup, layout);
            Model119Plant(setup, layout);
            Model126Blade(setup, layout);
            Model124Sheet(setup, layout);
            Model130Carve(setup, layout);
            PlaneLatch(setup, layout);
            // w26-contact-step 1.17: a range flight on a drone without the four legs' tips (model 105's skids and every older
            // fixture) is a kept audit of a model before 116, and flies 115's nearest face in the straw (ContactSpec.LayerFace off).
            if (!setup.Contacts.LegTips) setup.Contacts.LayerFace = false;
            edit?.Invoke(setup);
            core = new FlightCore(setup);
            OwnWake(core, ownWake, layout, airmode, edgewise == false);
            DescentBranch(core, descentBranch, wakeLevel, ownWake, layout, airmode, edgewise == false);
            var pilot = new SimPilot(core.Controller, foot + new Double3(0, stand + 1, 0));
            var record = new byte[LogFormat.StepSize];
            var e = new byte[LogFormat.EventSize];
            ulong hash = 0xCBF29CE484222325UL;
            StickSample held = default;
            int holdAt = -1;
            for (int k = 0; k < RangeSteps; k++)
            {
                ref readonly FlightState s = ref core.State;
                StickSample stick;
                if (k < 16) stick = new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 8 };
                else if (holdAt < 0)
                {
                    if (k >= 4000) pilot.Target = foot + new Double3(0, stand + 1 - 0.5 * (k - 4000) * FlightCore.Dt, 0);
                    stick = pilot.Sticks(core, k * FlightCore.StepUs);
                    if (k >= 4000 && s.Position.Y - (foot.Y + stand) < 0.1)
                    {
                        holdAt = k;
                        held = stick;
                        held.Roll = held.Pitch = held.Yaw = 0;
                    }
                }
                else
                {
                    stick = held;
                    stick.HostUs = k * FlightCore.StepUs;
                    if (k - holdAt >= 1500) stick.Throttle = 0;
                }
                core.Advance(stick);
                observe?.Invoke(core); // a trace (read-only)
                LogFormat.EncodeStep(record, core.State, stick, core.Trace);
                onRecord?.Invoke(record);
                hash = Fnv(hash, record, 0, skipAt < layout ? skipAt : layout);
                hash = Fnv(hash, record, skipAt + skipBytes, layout);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    LogFormat.EncodeEvent(e, core.State.Step, core.Events[i]);
                    hash = Fnv(hash, e, 0, e.Length);
                }
            }
            core.Wind.Dispose();
            return hash;
        }

        /// <summary>The tumble's setup: the repository drone's nominal body (L4, legs on) alone, no propulsion, air or
        /// contacts, launched 600 m up with a velocity and a spin off its principal axes (its I_yz and the payload's
        /// offset), falling under gravity.</summary>
        public static FlightSetup TumbleSetup(DroneSpec spec) => new FlightSetup
        {
            Seed = 0x450F,
            World = FlightWorld.Floor(),
            Mass = spec.BuildMass(spec.Nominal),
            StartPosition = new Double3(0, 600, 0),
            StartVelocity = new Double3(3, 2, -1),
            StartBodyRate = new Double3(2, -1, 3),
        };

        /// <summary>What the tumble keeps, each relative to its start: the angular momentum about the CoM in the world,
        /// the rotational energy, and the CoM's distance from semi-implicit Euler's exact discrete parabola (m); and how far
        /// the body rate wanders in body axes (rad/s), which a body without ω × I·ω never does.</summary>
        public struct TumbleChecks
        {
            public double Momentum, Energy, Parabola, Wander;
        }

        /// <summary>
        /// Flies the tumble golden (1.7, QA's review-base finding 3): TumbleSetup for 10 s, its hash every step's record.
        /// It guards the gyroscopic term on a body that has one, where the free-body golden's cube has none: a step that
        /// leaves out the momentum's transport into the new axes, or turns at the start's rate, fails its checks.
        /// </summary>
        public static ulong FlyTumble(DroneSpec spec, out FlightCore core, out TumbleChecks checks, int skipAt = Model112Layout, int skipBytes = 0,
            int layout = Model112Layout, Action<FlightSetup> edit = null)
        {
            FlightSetup setup = TumbleSetup(spec);
            if (layout < Model112Layout) CleanSensors(setup);
            Model112Gyro(setup, layout);
            Model123Packs(setup, layout);
            Model124Esc(setup, layout);
            Model119Plant(setup, layout);
            Model126Blade(setup, layout);
            Model124Sheet(setup, layout);
            Model130Carve(setup, layout);
            PlaneLatch(setup, layout);
            edit?.Invoke(setup);
            core = new FlightCore(setup);
            MassProperties b = setup.Mass.Properties;
            Double3 c = b.CenterOfMass;
            Double3 com0 = setup.StartPosition + Quat.Identity.Rotate(c);
            Double3 v0 = setup.StartVelocity + Double3.Cross(setup.StartBodyRate, c);
            Double3 l0 = b.Inertia * setup.StartBodyRate;
            double e0 = Double3.Dot(setup.StartBodyRate, l0);
            var record = new byte[LogFormat.StepSize];
            var e = new byte[LogFormat.EventSize];
            ulong hash = 0xCBF29CE484222325UL;
            checks = default;
            for (int k = 0; k < TumbleSteps; k++)
            {
                core.Advance(StickSample.Neutral);
                ref readonly FlightState s = ref core.State;
                LogFormat.EncodeStep(record, s, StickSample.Neutral, core.Trace);
                hash = Fnv(hash, record, 0, skipAt < layout ? skipAt : layout);
                hash = Fnv(hash, record, skipAt + skipBytes, layout);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    LogFormat.EncodeEvent(e, s.Step, core.Events[i]);
                    hash = Fnv(hash, e, 0, e.Length);
                }
                Double3 h = b.Inertia * s.BodyRate;
                double n = k + 1, dt = FlightCore.Dt;
                Double3 parabola = com0 + v0 * (n * dt) + FlightCore.Gravity * (dt * dt * n * (n + 1) / 2);
                checks.Momentum = DetMath.Max(checks.Momentum, (s.Attitude.Rotate(h) - l0).Length() / l0.Length());
                checks.Energy = DetMath.Max(checks.Energy, DetMath.Abs(Double3.Dot(s.BodyRate, h) - e0) / e0);
                checks.Parabola = DetMath.Max(checks.Parabola, (s.Position + s.Attitude.Rotate(c) - parabola).Length());
                checks.Wander = DetMath.Max(checks.Wander, (s.BodyRate - setup.StartBodyRate).Length());
            }
            return hash;
        }

        /// <summary>The wake grid's version (w7-farmland-wind 1.2, model 88): version 2's frontal porosity per lane, overlying wake and
        /// porosity-scaled boost, or version 1's rules. Every golden flown over an older model's record or in airmode (each kept audit
        /// of an older model) flies version 1, so it stays bit for bit; the audit of 1.2 against model 86 is
        /// GoldenFlightTests.WithVersion1WakesTheRangeGoldenIsModel76s.</summary>
        public static void Wakes(FlightSetup setup, bool? wakes2, int layout, bool airmode)
        {
            if (setup.Wind.Wakes != null && !(wakes2 ?? (!airmode && layout >= Model112Layout))) setup.Wind.Wakes.Version = 1;
        }

        /// <summary>The own wake's level (p7b-airframe design 3g): wakeLevel, or by default the measured one (RotorWakeSpec's 0.017 and
        /// its bound 3.66) wherever the own wake flies 3f's law, and model 92's (0.029 and 3) for every kept audit of an older
        /// model, the same flights OwnWake gives model 90's law, and for an audit that says ownWake false. Both are spec values in
        /// the header's tag 23, so a flight with model 92's is model 92's bit for bit. The audit of 3g against model 92 is
        /// GoldenFlightTests.WithModel92sWakeLevelEachGoldenIsModel93s.</summary>
        public static void WakeLevel(FlightSetup setup, bool? measured, bool? ownWake, int layout, bool airmode, bool older)
        {
            if (setup.RotorWake == null || (measured ?? ownWake ?? (!airmode && !older && layout >= Model112Layout))) return;
            Model92WakeLevel(setup.RotorWake);
        }

        /// <summary>Model 92's own-wake level and bound (3e: the record's peak to peak read as 4.2σ; the ring's 3σ).</summary>
        public static void Model92WakeLevel(RotorWakeSpec wake)
        {
            wake.ThrustSigma = 0.029;
            wake.Bound = 3;
        }

        /// <summary>The props' descent branch (p7b-airframe design 3h): passes, or by default both ways for the current pins and
        /// clipped (Propulsion.ClippedDescentBranch, model 94's) for every kept audit of an older model, the same flights WakeLevel
        /// gives model 92's level, and for an audit that says wakeLevel or ownWake false. The audit of 3h against model 94 is
        /// GoldenFlightTests.WithTheClippedDescentBranchEachGoldenIsModel94s.</summary>
        public static void DescentBranch(FlightCore core, bool? passes, bool? measured, bool? ownWake, int layout, bool airmode, bool older)
        {
            if (!(passes ?? measured ?? ownWake ?? (!airmode && !older && layout >= Model112Layout))) core.Propulsion.ClippedDescentBranch = true;
        }

        /// <summary>The own wake's law by flight state (p7b-airframe design 3f): ownWake, or by default on for the current pins and
        /// off (Propulsion.HoverWakeLaw, model 90's law) for every kept audit of an older model: one flown with airmode on, over
        /// an older record, or with an older model's switch (older: the edgewise flow off, the linear step, the sliding trail);
        /// any other full-record audit says ownWake false. The audit of 3f against model 90 is
        /// GoldenFlightTests.WithModel90sOwnWakeEachGoldenIsModel90s.</summary>
        public static void OwnWake(FlightCore core, bool? ownWake, int layout, bool airmode, bool older)
        {
            if (!(ownWake ?? (!airmode && !older && layout >= Model112Layout))) core.Propulsion.HoverWakeLaw = true;
        }

        /// <summary>The hull's moment (p7c-wind design 12, D-107): off in every flight, the goldens' too; hull on flies it (no pin:
        /// HullTests.WithTheHullAWindyPoweredFlightDiffersAndStaysBounded).</summary>
        public static void Hull(FlightSetup setup, bool? hull)
        {
            if (hull == true && setup.Aero != null) setup.Aero = WithTheHull(setup.Aero);
        }

        /// <summary>The field's turbulence by height (p7c-wind design 16) in a golden flight: on for the current pins, and off
        /// (WindSetup.OneScale, model 98's one-scale field) for every kept audit of an older model: the same flights DescentBranch
        /// gives model 95's branch (one flown with airmode on, over an older record, with an older model's switch, or an audit
        /// that says descentBranch, wakeLevel or ownWake false), and every older line's or wake grid's. The audit of design 16
        /// against model 98 is GoldenFlightTests.WithTheOneScaleFieldEachGoldenIsModel98s.</summary>
        public static void Scales(FlightSetup setup, bool scaled)
        {
            if (!scaled) setup.Wind.OneScale = true;
        }

        /// <summary>Model 117's air (w27-pilot-flight 1.5, model 119's cascade off: WindSetup.Gaussian): every golden flown over a record
        /// short of model 123's (Model123Layout: each golden's default, and every older one) flies the Gaussian field, so each kept audit
        /// stays bit for bit; the current pins and model 123's fly the intermittent field. A one-scale flight is Gaussian by its own preset.</summary>
        public static void Model117Air(FlightSetup setup, int layout)
        {
            if (layout < Model123Layout && !setup.Wind.OneScale) setup.Wind.Gaussian = true;
        }

        /// <summary>Model 119's plant (w27-pilot-flight 1.3d, D-174: models 105-119's props, the APC 10x4.5MR computed on two blades,
        /// their 16 g and 6.0e-5 kg·m² rotor, and the motors' 0.11 ohm): every golden flown over a record short of model 123's (Model123Layout; each
        /// golden's default, and every older one) flies it on drone.json's drone, so each kept audit stays bit for bit; the current pins and
        /// model 123's fly the three-blade plant (since model 124, w26-air-and-battery 1.2, the record before the cells is model 123's). The
        /// audit of model 121 against 119 is GoldenFlightTests.WithModel119sPlantEachGoldenIsModel119s.</summary>
        public static void Model119Plant(FlightSetup setup, int layout)
        {
            if (layout < Model123Layout) WithModel119sPlant(setup);
        }

        /// <summary>Model 119's props tables, props' mass (the four prop parts and the factory imbalance's prop), rotor inertia and
        /// motors' resistance in place of model 121's (drone.json's three-blade plant, by its k_T); any other plant (an older drone's
        /// fixture, the skids drone's, a test's own) is left as it is.</summary>
        public static void WithModel119sPlant(FlightSetup setup)
        {
            if (setup.Propulsion != null && setup.Propulsion.Props.ThrustCoefficient == Model121ThrustCoefficient) Model119Propulsion(setup.Propulsion);
            Model119Props(setup);
        }

        // Model 119's tables, rotor inertia and resistance.
        static void Model119Propulsion(PropulsionSpec propulsion)
        {
            ref DroneProps p = ref propulsion.Props;
            p.ThrustCoefficient = 1.4e-5;
            p.TorqueRatio = 0.0144;
            p.ReferenceRpm = 9000;
            p.StaticRpm = new double[] { 1000, 2000, 3000, 4000, 5000, 6000, 7000, 8000, 9000, 10000, 11000, 12000, 13000, 14000, 15000, 16000, 17000, 18000, 19000, 20000 };
            p.StaticThrustRatio = new[] { 0.9788, 0.9815, 0.9843, 0.9861, 0.988, 0.9908, 0.9935, 0.9963, 1, 1.0037, 1.0083, 1.0129, 1.0185, 1.024, 1.0314, 1.0388, 1.0462, 1.0554, 1.0656, 1.0766 };
            p.StaticTorqueRatio = new[] { 1.2274, 1.1214, 1.0749, 1.0465, 1.0284, 1.0155, 1.0078, 1.0026, 1, 0.9974, 0.9974, 1, 1.0026, 1.0052, 1.0129, 1.0181, 1.0284, 1.0388, 1.0517, 1.0749 };
            p.InflowAdvanceRatio = new[] { 0, 0.0405, 0.0811, 0.1216, 0.1621, 0.2027, 0.2432, 0.2837, 0.3242, 0.3648, 0.4053, 0.4458, 0.4864, 0.5269, 0.5674, 0.5877 };
            p.InflowThrustRatio = new[] { 1, 0.9612, 0.9178, 0.8689, 0.8163, 0.7581, 0.6944, 0.626, 0.5522, 0.4737, 0.3924, 0.3075, 0.2207, 0.132, 0.0443, 0 };
            p.InflowTorqueRatio = new[] { 1, 1.0026, 1.0026, 0.9974, 0.9819, 0.9587, 0.9276, 0.8889, 0.8372, 0.7752, 0.7054, 0.6253, 0.5349, 0.4367, 0.3307, 0.2765 };
            for (int i = 0; i < propulsion.Motors.Length; i++)
            {
                if (propulsion.Motors[i].Resistance == 0.096) propulsion.Motors[i].Resistance = 0.11;
                if (propulsion.Motors[i].RotorInertia == 8.0e-5) propulsion.Motors[i].RotorInertia = 6.0e-5;
            }
        }

        // Model 119's 16 g props where drone.json's 23.3 g ones fly (the tumble's body has them too): the mass build, the factory
        // imbalance's prop and the arms' modes.
        static void Model119Props(FlightSetup setup)
        {
            if (setup.Mass == null) return;
            bool moved = false;
            for (int k = 0; k < setup.Mass.PartCount; k++)
            {
                string name = setup.Mass.Part(k).Name;
                if (name == null || !name.StartsWith("prop_", StringComparison.Ordinal) || setup.Mass.Part(k).Mass != 0.0233) continue;
                setup.Mass.SetPartMass(k, 0.016);
                moved = true;
            }
            if (setup.Asymmetry != null && setup.Asymmetry.PropMass == 0.0233) setup.Asymmetry.PropMass = 0.016;
            // The arms' tip masses and twist on those props, in DroneSpec.BuildModes' arithmetic.
            if (!moved || setup.Modes == null) return;
            string[] corners = { "rr", "fr", "rl", "fl" };
            for (int i = 0; i < 4; i++)
            {
                int motor = PartOf(setup.Mass, "motor_" + corners[i]), prop = PartOf(setup.Mass, "prop_" + corners[i]), arm = PartOf(setup.Mass, "arm_" + corners[i]);
                if (motor < 0 || prop < 0 || arm < 0) return;
                setup.Modes.TipMass[i] = setup.Mass.Part(motor).Mass + setup.Mass.Part(prop).Mass + setup.Modes.ArmTipShare * setup.Mass.Part(arm).Mass;
                double plane = setup.Mass.Part(arm).Position.Y;
                setup.Modes.TwistMoment[i] = 0;
                setup.Modes.TwistInertia[i] = 0;
                foreach (int k in new[] { motor, prop })
                {
                    DronePart part = setup.Mass.Part(k);
                    double h = part.Position.Y - plane;
                    setup.Modes.TwistMoment[i] += part.Mass * h;
                    setup.Modes.TwistInertia[i] += part.Mass * h * h + (part.Kind == PartKind.Cylinder
                        ? part.Mass * (3 * part.Diameter * part.Diameter / 4 + part.Length * part.Length) / 12
                        : part.Mass * (part.Size.Y * part.Size.Y + part.Size.Z * part.Size.Z) / 12);
                }
            }
        }

        static int PartOf(MassModel mass, string name)
        {
            for (int k = 0; k < mass.PartCount; k++)
                if (mass.Part(k).Name == name) return k;
            return -1;
        }

        /// <summary>Model 130's carve (w27-pilot-flight 1.6d): every golden flown over a record short of GrooveLayout (EscClockLayout and every
        /// older one) keeps no groove in soil (ContactSpec.Groove off), so each kept audit stays bit for bit; the current pins
        /// keep it. It also bends its blades steadily to the root (ContactSpec.StrikeReach off, model 133 on, 1.9a), which every model
        /// to 131 did.</summary>
        public static void Model130Carve(FlightSetup setup, int layout)
        {
            if (!(layout < GrooveLayout) || setup.Contacts == null) return;
            setup.Contacts.Groove = false;
            setup.Contacts.StrikeReach = false;
        }

        /// <summary>The plane's latch (w27-pilot-flight 1.13: every golden flown over a record short of GrooveLayout, model 130's and every
        /// older one) keeps a latched pair's plane past its box's edge and reads a capsule over its plane's point (ContactSpec.FaceLatch
        /// and ExitDepth off), so each kept audit stays bit for bit; the current pins fly the face and the way out.</summary>
        public static void PlaneLatch(FlightSetup setup, int layout)
        {
            if (layout < GrooveLayout) WithPlaneLatch(setup);
        }

        /// <summary>The latch of model 139 and every older one (w27-pilot-flight 1.13), whatever the record: for the audits flown over the
        /// whole of it.</summary>
        public static void WithPlaneLatch(FlightSetup setup)
        {
            if (setup.Contacts != null) setup.Contacts.FaceLatch = setup.Contacts.ExitDepth = false;
        }

        /// <summary>Model 126's blade (w27-pilot-flight 1.9h-1: every golden flown over a record short of GrooveLayout, model 130's and every
        /// older one) flies letter T's blade on the 5-inch helix, so each kept audit stays bit for bit; the current pins fly drone.json's, the
        /// prop as measured.</summary>
        public static void Model126Blade(FlightSetup setup, int layout)
        {
            if (layout < GrooveLayout) WithModel126sBlade(setup);
        }

        /// <summary>Models 126 to 137's blade in place of drone.json's measured one (the known-wrong of model 138): letter T's edge-on
        /// planform, its thickness and the 5-inch helix (its literals are drone.json's at e665e4ef), its fit
        /// of α_L0 and c_d0, no root mass, in the damaged rotor, the strikes, the resting blades, the shafts, the flapping and the interference.
        /// The flapping of any drone goes back on its pitch's helix, which every model to 137 flew.</summary>
        public static void WithModel126sBlade(FlightSetup setup)
        {
            PropulsionSpec propulsion = setup.Propulsion;
            RotorFlappingSpec f = setup.Flapping;
            PropBlade now = propulsion?.Rotor?.Blade, old = null;
            bool measured = propulsion != null && propulsion.Props.Blades == 3;
            if (measured && now != null)
            {
                old = Model126Sheet(now);
                propulsion.Rotor = new DamagedRotorSpec { Blade = old, LiftSlope = propulsion.Rotor.LiftSlope, ZeroLiftAngle = -0.1286, ProfileDrag = 0.066 };
            }
            if (f != null)
            {
                if (measured)
                {
                    f.ZeroLiftAngle = -0.1286;
                    f.ProfileDrag = 0.066;
                    if (old != null) f.BladeInertia = old.BladeInertia(f.Radius);
                    for (int k = 0; old != null && k < f.Stations.Length; k++) f.Chords[k] = old.ChordAt(f.Stations[k]);
                }
                f.OnTheHelix(propulsion != null ? propulsion.Props.Pitch : 0.127);
            }
            if (old == null) return;
            if (setup.Interference != null)
                for (int k = 0; k < setup.Interference.Stations.Length; k++) setup.Interference.Chords[k] = old.ChordAt(setup.Interference.Stations[k]);
            if (setup.Contacts != null) BladeShapes(setup, old, 3);
        }

        // Model 126's blade sheet on another's stations, hub and material: drone.json's three columns at e665e4ef, no root mass.
        static PropBlade Model126Sheet(PropBlade b) => new PropBlade
        {
            Stations = b.Stations, Chord = Model126Chord, Thickness = Model126Thickness, SectionAngle = Model126Angle, Fill = b.Fill,
            HubDiameter = b.HubDiameter, HubThickness = b.HubThickness, HubBore = b.HubBore, Conditioned = b.Conditioned, Density = b.Density,
            FlexuralModulus = b.FlexuralModulus, FlexuralStrength = b.FlexuralStrength, CrushStrength = b.CrushStrength,
            FractureEnergy = b.FractureEnergy, ProportionalLimit = b.ProportionalLimit, Hardness = b.Hardness,
        };

        static readonly double[] Model126Chord =
        {
            0.016315, 0.016945, 0.017575, 0.018205, 0.018835, 0.019465, 0.020095, 0.020725, 0.021355, 0.021985,
            0.022615, 0.023, 0.023, 0.023, 0.023, 0.023, 0.0223625, 0.0216875, 0.0210125, 0.0203375,
            0.0197684, 0.0193051, 0.0188419, 0.0183787, 0.0179154, 0.0174522, 0.016989, 0.0165257, 0.0159279, 0.0153221,
            0.0147163, 0.0141106, 0.0135048, 0.0128333, 0.0118333, 0.0108333, 0.0098333, 0.00871, 0.0065777, 0.0034671,
        };
        static readonly double[] Model126Thickness =
        {
            0.0055361, 0.0054513, 0.0053442, 0.0052149, 0.0050634, 0.0048897, 0.0046938, 0.0044757, 0.0042354, 0.0041871,
            0.0042691, 0.0043032, 0.0042646, 0.004226, 0.0041874, 0.0041487, 0.0039962, 0.0038392, 0.0036844, 0.0035319,
            0.0033999, 0.0032878, 0.0031773, 0.0030684, 0.0029609, 0.0028551, 0.0027508, 0.002648, 0.0025255, 0.0024037,
            0.002284, 0.0021663, 0.0020506, 0.0019271, 0.0017571, 0.0015904, 0.0014271, 0.0012495, 0.0009326, 0.0004857,
        };
        static readonly double[] Model126Angle =
        {
            0.960739, 0.871916, 0.794608, 0.727473, 0.669126, 0.618274, 0.57378, 0.534668, 0.500117, 0.469444,
            0.442079, 0.41755, 0.395463, 0.375489, 0.357353, 0.340823, 0.325702, 0.311823, 0.299045, 0.287245,
            0.276318, 0.266173, 0.25673, 0.247922, 0.239686, 0.23197, 0.224728, 0.217917, 0.2115, 0.205446,
            0.199724, 0.194308, 0.189175, 0.184303, 0.179673, 0.175268, 0.171071, 0.167069, 0.163248, 0.159597,
        };

        /// <summary>Model 124's blade sheet (w27-pilot-flight 1.3d's second part: every golden flown over a record short of Model126Layout:
        /// Model124Layout and every older one) flies two blades a prop, so each kept audit stays bit for bit; the current pins fly
        /// drone.json's three over the whole record. The audit of model 126 against 124 is
        /// GoldenFlightTests.WithTheTwoBladeSheetEachGoldenIsModel124s.</summary>
        public static void Model124Sheet(FlightSetup setup, int layout)
        {
            if (layout < Model126Layout) WithTheTwoBladeSheet(setup);
        }

        /// <summary>Model 124's two-blade sheet in place of drone.json's three blades (the known-wrong of model 126): two blades a prop
        /// in the damaged rotor, the strikes, the resting blades, the pitch draws and the flapping, model 119's 16 g prop's sections on
        /// the 4.5-inch helix and APC's fit of α_L0 and c_d0 (RotorFlappingSpec's own). The flapping's and the interference's chords go
        /// back to the law in code that every model to 124 flew, on any drone's file; an older drone's file keeps its own two
        /// blades.</summary>
        public static void WithTheTwoBladeSheet(FlightSetup setup)
        {
            if (setup.Flapping != null) TwoBladeChords(setup.Flapping.Stations, setup.Flapping.Chords);
            if (setup.Interference != null) TwoBladeChords(setup.Interference.Stations, setup.Interference.Chords);
            PropulsionSpec propulsion = setup.Propulsion;
            if (propulsion == null || propulsion.Props.Blades != 3) return;
            propulsion.Props.Blades = 2;
            propulsion.Props.Pitch = 0.1143;
            PropBlade three = propulsion.Rotor?.Blade, two = null;
            if (three != null)
            {
                two = new PropBlade
                {
                    Stations = three.Stations, Chord = TwoBladeChord, Thickness = TwoBladeThickness, SectionAngle = TwoBladeAngle, Fill = three.Fill,
                    HubDiameter = 0.019, HubThickness = 0.008, HubBore = 0.005, Conditioned = three.Conditioned, Density = three.Density,
                    FlexuralModulus = three.FlexuralModulus, FlexuralStrength = three.FlexuralStrength, CrushStrength = three.CrushStrength,
                    FractureEnergy = three.FractureEnergy, ProportionalLimit = three.ProportionalLimit, Hardness = three.Hardness,
                };
                propulsion.Rotor = new DamagedRotorSpec { Blade = two };
            }
            if (setup.Asymmetry != null) setup.Asymmetry.Blades = 2;
            if (setup.Flapping != null)
            {
                RotorFlappingSpec f = setup.Flapping, sections = new RotorFlappingSpec();
                double prop = 0; // the flown prop part's, for a drone without its blade table (BuildFlapping's uniform rod)
                for (int k = 0; setup.Mass != null && k < setup.Mass.PartCount; k++)
                    if (setup.Mass.Part(k).Name == "prop_rr") prop = setup.Mass.Part(k).Mass;
                f.Blades = 2;
                f.BladeInertia = two != null ? two.BladeInertia(f.Radius) : prop / 2 * f.Radius * f.Radius / 3;
                f.ZeroLiftAngle = sections.ZeroLiftAngle;
                f.ProfileDrag = sections.ProfileDrag;
                for (int k = 0; k < f.Stations.Length; k++) f.Angles[k] = f.HelixAngle(0.1143, f.Stations[k]);
            }
            if (setup.Contacts == null || two == null) return;
            BladeShapes(setup, two, 2);
        }

        // DroneSpec.AddBlades' shapes of a sheet's first blades in place of the setup's, each segment as thick as that sheet's.
        static void BladeShapes(FlightSetup setup, PropBlade two, int blades)
        {
            var shapes = new System.Collections.Generic.List<ContactShape>();
            var seen = new int[4];
            double[] ends = ContactSpec.BladeSegmentEnds;
            foreach (ContactShape shape in setup.Contacts.Shapes)
            {
                ContactShape kept = shape;
                if (shape.Role == ContactRole.Blade)
                {
                    int n = seen[shape.Corner]++, segment = n / 2 % ends.Length;
                    if (n >= 2 * blades * ends.Length) continue;
                    double from = segment == 0 ? two.Stations[0] - two.Span / 2 : ends[segment - 1];
                    kept.Radius = 0;
                    for (int k = 0; k < two.Stations.Length; k++)
                        if (two.Stations[k] + two.Span / 2 > from && two.Stations[k] - two.Span / 2 < ends[segment]) kept.Radius = DetMath.Max(kept.Radius, two.Thickness[k] / 2);
                    if (segment == ends.Length - 1) setup.Contacts.BladeRestSpeed = kept.Radius / (setup.Propulsion.Props.Diameter / 2 * FlightCore.Dt);
                }
                shapes.Add(kept);
            }
            setup.Contacts.Shapes = shapes.ToArray();
        }

        // The chord law of the two-blade sheet at a spec's stations: 18 mm at 0.1 R, 26 mm at 0.3 R, 8 mm at the tip.
        static void TwoBladeChords(double[] stations, double[] chords)
        {
            for (int k = 0; k < chords.Length; k++)
            {
                double x = stations[k];
                chords[k] = x < 0.3 ? 0.018 + (x - 0.1) / 0.2 * 0.008 : 0.026 - (x - 0.3) / 0.7 * 0.018;
            }
        }

        // Model 124's props.blade: chord_m, thickness_m and section_angle_rad at the 40 stations (its fill and material are drone.json's still).
        static readonly double[] TwoBladeChord = { 0.01845, 0.01935, 0.02025, 0.02115, 0.02205, 0.02295, 0.02385, 0.02475, 0.02565, 0.0256464, 0.0250679, 0.0244893, 0.0239107, 0.0233321, 0.0227536, 0.022175, 0.0215964, 0.0210179, 0.0204393, 0.0198607, 0.0192821, 0.0187036, 0.018125, 0.0175464, 0.0169679, 0.0163893, 0.0158107, 0.0152321, 0.0146536, 0.014075, 0.0134964, 0.0129179, 0.0123393, 0.0117607, 0.0111821, 0.0106036, 0.010025, 0.0094464, 0.0088679, 0.0082893 };
        static readonly double[] TwoBladeThickness = { 0.0054041, 0.0053733, 0.0053152, 0.0052296, 0.0051167, 0.0049764, 0.0048087, 0.0046137, 0.0043912, 0.0042162, 0.0040847, 0.003955, 0.0038269, 0.0037005, 0.0035758, 0.0034527, 0.0033313, 0.0032116, 0.0030936, 0.0029773, 0.0028626, 0.0027496, 0.0026383, 0.0025286, 0.0024207, 0.0023144, 0.0022098, 0.0021068, 0.0020056, 0.001906, 0.0018081, 0.0017119, 0.0016173, 0.0015244, 0.0014332, 0.0013437, 0.0012559, 0.0011697, 0.0010852, 0.0010024 };
        static readonly double[] TwoBladeAngle = { 0.910443, 0.819644, 0.741983, 0.675557, 0.618568, 0.569438, 0.526842, 0.489685, 0.457074, 0.428279, 0.40271, 0.37988, 0.359393, 0.34092, 0.32419, 0.308974, 0.295083, 0.282354, 0.270653, 0.259862, 0.249881, 0.240624, 0.232016, 0.223993, 0.216498, 0.209481, 0.202899, 0.196712, 0.190888, 0.185394, 0.180204, 0.175294, 0.170642, 0.166229, 0.162036, 0.158047, 0.154249, 0.150627, 0.147171, 0.143868 };

        /// <summary>drone.json's k_T since model 121, N/(rad/s)²: what marks its plant.</summary>
        public const double Model121ThrustCoefficient = 2.136e-5;

        /// <summary>The airframe's drag with the hull's moment flown (AeroSpec.HullOn).</summary>
        public static AeroSpec WithTheHull(AeroSpec aero)
        {
            AeroSpec a = aero.Clone();
            a.HullOn = true;
            return a;
        }

        /// <summary>The edgewise flow's thrust and torque (D-087, model 76; RotorFlappingSpec.EdgewiseThrust) in a golden flight: edgewise,
        /// or by default on for the current pins and off for every kept audit of an older model (one flown with airmode on, or over a
        /// parent's layout short of Model112Layout), whose pins predate it. The audit of model 76 against 75 is
        /// GoldenFlightTests.WithoutTheEdgewiseFlowEachGoldenIsModel75s.</summary>
        public static void Edgewise(FlightSetup setup, bool? edgewise, int layout, bool airmode)
        {
            if (edgewise ?? (!airmode && layout >= Model112Layout)) return;
            if (setup.Flapping != null) setup.Flapping.EdgewiseThrust = false;
            WithoutTheStems(setup); // every golden flown without the edgewise thrust is a kept audit of a model before w9 2.2
        }

        /// <summary>A flight without w9-village-physics 2.2's physics: no stems on the props (ContactSpec.Stems) and no strike loading
        /// an arm at its tip (AirframeModesSpec.StrikeLoad, G8), as every model before it flew. Each kept audit flies it (Edgewise).</summary>
        public static void WithoutTheStems(FlightSetup setup)
        {
            if (setup.Contacts != null) setup.Contacts.Stems = false;
            if (setup.Modes != null) setup.Modes.StrikeLoad = false;
        }

        /// <summary>The clean sensors (model 68's airframe and gyro, p7f-damage 1.6, the losses): the arms stiff in their plane and no gyro range.
        /// Every golden flown over an older model's record (a layout short of Model112Layout) flies them, so each kept audit of
        /// models up to 68 and of 70–73 stays bit for bit; the audit of model 72 against 68 is GoldenFlightTests.WithTheCleanSensorsEachGoldenIsModel68s,
        /// of model 75 against 73 WithTheCleanSensorsEachGoldenIsModel77s.</summary>
        public static void CleanSensors(FlightSetup setup)
        {
            if (setup.Modes != null) setup.Modes.ArmInPlane = false;
            setup.GyroRange = 0;
        }

        /// <summary>Model 112's gyro (w26-pid-wobble 1.2): every golden flown over a record short of model 123's (Model123Layout;
        /// Model112Layout, each golden's default, and every older one) reads the ramp of models up to 112 (FlightSetup.Gyro null), so
        /// each kept audit stays bit for bit; the current pins and model 123's fly the board's gyro.</summary>
        public static void Model112Gyro(FlightSetup setup, int layout)
        {
            if (layout < Model123Layout) setup.Gyro = null;
        }

        /// <summary>Model 124's ESC (w27-pilot-flight 1.6a): every golden flown over a record short of Model127Layout (Model126Layout and
        /// every older one) flies it (WithModel124sEsc), and one flown over Model127Layout flies model 127's (1.9e, WithModel127sEsc), so
        /// each kept audit stays bit for bit; the current pins fly the firmware's rules on its clock. Every one flown over a record short of
        /// GrooveLayout flies Bluejay 0.21's start whatever drone.json names (WithBluejay021, w27-pilot-flight 1.10f): the current record
        /// flies the file's own.</summary>
        public static void Model124Esc(FlightSetup setup, int layout)
        {
            if (layout < Model127Layout)
            {
                WithModel124sEsc(setup);
                return;
            }
            if (layout < GrooveLayout) WithBluejay021(setup);
            if (layout < EscClockLayout) WithModel127sEsc(setup);
        }

        /// <summary>
        /// The setup's ESCs on Bluejay 0.21's rules, as models 127 to 139 flew drone.json (the known-wrong of w27-pilot-flight 1.10f, D-195: a
        /// start at 5 of 255 held to its end, three failed starts), where the file now names Bluejay 0.19.2 (EscDisarm.Bluejay019). A setup
        /// on any other firmware, or on none, is left as it is. It keeps the release one value of drone.json: every kept audit still flies
        /// the firmware its model flew (Model124Esc). With the file's value set back each golden is the line's own run before 1.10f, every
        /// one of `fb --golden`'s 70 lines (the unit's branch on esc_disarm bluejay beside the line at b657f7c9, model 139, whose hashes are 138's), so the start is
        /// the whole of each move. Audited case by case over the current record, the hashes `fb --golden` prints:
        /// - powered (0x059A54E2D489C89A) and rain (0x5DA3FC002109013E) begin flying, each ESC in its run, and lose no run in their 10 s;
        ///   the tumble (0xAB0D6A6C3F80F064) and the free body fly no rotor: none moves a bit.
        /// - contact (0x205D002A75B18139 to 0x9AFF9E965D4339DD) arms on the ground and moves from its first start, which begins 0.101 s
        ///   after the arm and has its rotors at the idle 0.3 s after it, where the line had 0.76 s: 2 impacts and its end 0.1996 m up on 4
        ///   touching pairs, both ways.
        /// - range (0x033025A2D7FCF2C0 to 0xDC0D1AB5B7D94D35; without its map's cuts the same flight) arms on the ground: 5 impacts and its
        ///   end 0.2074 m up on 4 pairs, both ways.
        /// - tether (0xE6C778E4F819BBDE to 0x083DA2AB117132CE) arms on the ground: 7.196 m paid out for 6.464, 18 nodes for 11, one safe
        ///   step and one step past its solves' budget both ways, its end 0.1996 m up both ways.
        /// </summary>
        public static void WithBluejay021(FlightSetup setup)
        {
            PropulsionSpec p = setup.Propulsion;
            if (p?.Esc == null || p.Motors[0].EscDisarm != EscDisarm.Bluejay019) return;
            for (int i = 0; i < p.Motors.Length; i++) p.Motors[i].EscDisarm = EscDisarm.Bluejay;
            p.Esc = EscFirmware.Of(EscDisarm.Bluejay);
        }

        /// <summary>The setup's ESCs as model 127 flew them (EscFirmware.PeriodRegister off): a running rotor lost the instant it is under its
        /// firmware's minimum speed, the limit by speed read from the speed itself.</summary>
        public static void WithModel127sEsc(FlightSetup setup)
        {
            if (setup.Propulsion?.Esc != null) setup.Propulsion.Esc.PeriodRegister = false;
        }

        /// <summary>The setup's ESCs as models 124 to 126 flew them: no power rules (PropulsionSpec.Esc null), and drone.json's disarm rule then,
        /// BLHeli_S's, where D-183 has Bluejay's.</summary>
        public static void WithModel124sEsc(FlightSetup setup)
        {
            if (setup.Propulsion != null) WithModel124sEsc(setup.Propulsion);
        }

        public static void WithModel124sEsc(PropulsionSpec propulsion) => CrosswindScenario.UnprotectedEsc(propulsion);

        /// <summary>Model 123's packs (w26-air-and-battery 1.2): every golden flown over a record short of model 124's
        /// (Model124Layout; Model123Layout and every older one) flies its packs without their cell blocks (DronePack.Cell null: n_s·OCV behind
        /// n_s·R/n_p), so each kept audit stays bit for bit; the current pins fly drone.json's cells over the whole record.</summary>
        public static void Model123Packs(FlightSetup setup, int layout)
        {
            if (layout < Model124Layout) WithoutTheCells(setup);
        }

        /// <summary>The setup's packs without their cell blocks (model 123's packs): a pack without the block flies model 123's lines.</summary>
        public static void WithoutTheCells(FlightSetup setup)
        {
            if (setup.Propulsion == null) return;
            foreach (DronePack pack in setup.Propulsion.Packs) pack.Cell = null;
        }

        /// <summary>The contacts' one pass (w26-contact-step 1.15): every golden flown over a record short of LogFormat.StepSize
        /// (Model112Layout, each golden's default, and every older one) takes each step that touches in one pass, the step of every
        /// model before the passes (FlightSetup.ContactsInOnePass), so each kept audit stays bit for bit; the current pins fly the
        /// passes over the whole record. onePass, when given, says which. Since model 124 (w26-air-and-battery 1.2, the packs' cells
        /// in format 75's record) the switch is model 123's record (Model123Layout), so a golden flown there flies the passes as the
        /// line's 123 did.</summary>
        public static void OnePass(FlightSetup setup, bool? onePass, int layout) => setup.ContactsInOnePass = onePass ?? layout < Model123Layout;

        // D-064's sources off for an audit against model 19: no rotor wake (wake), the motors' resistance, friction and inertia
        // undrawn (motors). The re-ingested wash's published numbers and its torque have no switch (their audit was a
        // temporary edit, GoldenFlights' notes). yawI false: model 34's yaw I (Model34YawI).
        static void WithoutD064(FlightSetup setup, bool wake, bool motors, bool yawI)
        {
            if (!wake) setup.RotorWake = null;
            if (!motors && setup.Asymmetry != null) setup.Asymmetry.ResistanceSigma = setup.Asymmetry.FrictionSigma = setup.Asymmetry.InertiaSigma = 0;
            if (!yawI) setup.Settings.i_yaw = Model34YawI;
        }

        /// <summary>Model 34's yaw I (the kept audits since model 36): FcSettings.Default's i_yaw 30 with Betaflight's × 2.5
        /// undone. It is the double just under 12, whose yaw Ki, (ITERM_SCALE × i) × 2.5, is model 34's ITERM_SCALE × 30 bit
        /// for bit; 12 itself rounds one ulp above it (FlightControllerTests.TheGainsCarryBetaflightsScaling). Every golden
        /// flown on it is model 34's, and every kept audit of an earlier model flies it.</summary>
        public const double Model34YawI = 11.999999999999998;

        /// <summary>The spec without props.blade (p7f-damage 1.2's audit): no blades as elements, no pitch draws and the
        /// flapping's uniform-rod inertia, so every golden flies model 26's bits. Pass a freshly parsed spec: it is changed in
        /// place.</summary>
        public static DroneSpec WithoutTheBlade(DroneSpec spec)
        {
            spec.Blade = null;
            return spec;
        }

        /// <summary>p7f-damage 1.2's own share (the audit's switch): the blades' factory pitch draws off, so every rotor stays
        /// sound and skips its blades' path.</summary>
        public static void WithoutThePitch(FlightSetup setup)
        {
            if (setup.Asymmetry != null) setup.Asymmetry.BladePitchBound = 0;
        }

        /// <summary>The flapping's blade inertia back at model 26's uniform rod, m/N_b·R²/3 of the prop part (the audit's switch
        /// for the inertia's share), in BuildFlapping's arithmetic.</summary>
        public static Action<FlightSetup> WithTheRodsInertia(DroneSpec spec) => setup =>
        {
            if (setup.Flapping == null) return;
            double radius = spec.Props.Diameter / 2, mass = spec.Parts[spec.PartIndex("prop_rr")].Mass;
            setup.Flapping.BladeInertia = mass / spec.Props.Blades * radius * radius / 3;
        };

        public static ulong Fnv(ulong h, byte[] bytes, int from, int to)
        {
            for (int i = from; i < to; i++) h = unchecked((h ^ bytes[i]) * 0x100000001B3UL);
            return h;
        }
    }
}
