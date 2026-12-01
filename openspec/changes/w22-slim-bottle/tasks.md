# Tasks

Each task is its own branch off this one, merged into the build branch (`unity/physics/physics-integration-2--w3-preview`) for the pilot's build. 1.1 first; 1.2 after it.

- [ ] 1.1 [physics-engineer] **The slim bottle in the physics** (D-127). Branch `--w22-slim-bottle`. No GPU, no Unity.
  - Research the filling's bulk density (published, cited) and settle the length (at most the bottle's present 0.26 m overall) and the diameter's law over 0–2 kg, each value labelled.
  - The mass part, the contact shapes and the silhouette's share follow. The empty drone and every golden without a payload are unchanged bit for bit; the others are audited case by case.
  - Verify: at 1.5 kg pressed up under T02's floor, the sweep of lean from 0° gives the angle of the first blade pass, against D-127's 4.7° (derived). `FloorTests` pins it at 1, 1.5 and 2 kg.
  - Verify: the pilot's two under-floor passes of 2026-12-01 (the logs' steps just before each pass, then the logged sticks) with the slim bottle: whether and when blades meet the floor, and how the drone ends. Reported as found.
  - The handling measured before and after at 1 and 2 kg: centre of mass, inertia, hover stick, the roll and pitch steps.
- [ ] 1.2 [asset-artist, game-developer] **The drawn bottle** (D-127): `D01_bottle`'s params and generator, its scale in the flight, the smoke test's check, the object sheet, the review sheet. Needs the GPU, on the pilot's word.
- [ ] 2.1 [qa-engineer] Review, on the pilot's word.
