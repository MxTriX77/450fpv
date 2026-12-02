# Spec Delta

## Purpose

Where a look, a scene effect and an optical layer plug into the rendering, so the next one is added in one place and the ported analog chain is never touched: one keyword block for lit shaders, one ordered owner for the scene's extra passes, and one slot for optical layers ahead of the feed's sensor (VIS-01, REAL-01 to REAL-05).

## ADDED Requirements

### Requirement: Every lit shader takes its keywords from one block
The project's lit shaders, the wet copies and the pack's own shaders SHALL take URP's keyword lines from one include, not from hand-copied lines. Each shader's keyword set SHALL be the set it had before. A surface law (the wet law) SHALL be a second include, and one test SHALL check that it comes before URP's lighting include in every shader that pulls it. Moving the lines SHALL change no variant count and no drawn pixel.

#### Scenario: The variants are the same
- **WHEN** `python tools/shader_report.py` reads one build's log before the move and one after
- **THEN** every shader's variants after stripping are the same in both

#### Scenario: The picture is unchanged
- **WHEN** the feed stills, the lens stills, the wet stills and the map stills are captured before and after
- **THEN** every still that was byte-stable across two captures at the base is byte for byte the same, and every other still's luma and fine-structure measures stay within its own base-to-base noise

#### Scenario: No hand-copied line is left
- **WHEN** the lit shaders are searched for URP's keyword lines
- **THEN** they are found in the include alone

#### Scenario: A wrong include order fails
- **WHEN** a shader is made to pull the surface law after URP's lighting include
- **THEN** the order test fails and names the shader

### Requirement: The scene's extra passes have one owner and a written order
The passes drawn on top of the scene (the pieces, the dust, the rain's extinction) SHALL be scheduled by one renderer feature that holds their order as a list and the rule for which cameras get them. The order SHALL be the one captured from the build before, written down with each pass's camera. No other code SHALL hook the camera's rendering to draw a scene effect. Giving the passes one owner SHALL change no drawn pixel.

#### Scenario: Today's order is on record first
- **WHEN** the note in the change's folder is read
- **THEN** it lists each extra pass of a rain flight with dust, in the order a captured frame shows, with the camera each is drawn on

#### Scenario: The same frame
- **WHEN** a still with rain and dust in the same frame is captured before and after
- **THEN** it is byte for byte the same if it was byte-stable across two captures at the base, and otherwise its luma and fine-structure measures stay within its own base-to-base noise

#### Scenario: The same passes in the same order
- **WHEN** a frame of the same rain flight is captured after the change
- **THEN** its extra passes are the ones in the note, in the note's order, on the same cameras

#### Scenario: One owner
- **WHEN** the app's sources are searched for hooks on the camera's rendering
- **THEN** none draws a scene effect outside the feature

### Requirement: Optical layers ahead of the sensor share one slot
The passes that write the feed's pre-sensor layer (the lens's water today) SHALL be a list, scheduled in order in one place, and the field pass SHALL mix the layer in once. Adding an optical layer SHALL add a pass to the list and SHALL NOT add a keyword to the field pass. The ported analog chain (the encode, field and output passes, their constants and their schedule, and the OSD) SHALL NOT change. Introducing the slot SHALL change no pixel of the feed, dry or wet.

#### Scenario: The feed is the same, dry and wet
- **WHEN** `FeedCapture.Stills` and `FeedCapture.Lens` are captured before and after
- **THEN** every still that was byte-stable across two captures at the base is byte for byte the same, and every other still's luma and fine-structure measures stay within its own base-to-base noise

#### Scenario: The feed's own tests pass
- **WHEN** `dotnet test tools/feedtests` runs
- **THEN** it passes

#### Scenario: The ported chain is untouched
- **WHEN** the unit's diff of the feed's shader is read
- **THEN** it holds lines of the linear-scene pass and the lens pass only

#### Scenario: No new variant
- **WHEN** the shader report reads one build's log before and one after
- **THEN** the feed shader's variants after stripping are the same

#### Scenario: The passes cost the same
- **WHEN** the flight-view bench reports GPU time per pass before and after, in Severe rain
- **THEN** the feed's passes agree within the bench's own run-to-run tolerance: 10 % for each pass above 0.5 ms
