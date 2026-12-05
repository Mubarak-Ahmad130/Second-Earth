# Second Earth

Phase 2 adds the playable Mars landing, third-person controls, rifle, pickups,
and survival HUD. The landing scene builds its gameplay objects after generating
the terrain and continues to use the Phase 1 arrival checkpoint.

## Setup

1. Use Unity Hub to install **Unity 6000.6.0f1** and activate your Unity license.
   For a standalone test build, install support for your target desktop platform.
2. In a terminal at the repository root, run `git lfs install` and
   `git lfs pull`. Open this folder in Unity Hub and wait for the Console to
   finish compiling.
3. Run **SecondEarth → Auto Setup Everything**. This creates the four scenes in
   `Assets/SecondEarthGenerated/Scenes`, assigns the URP Volume profile and
   cinematic shot data, generates the lander and colonist prefabs, and bakes
   navigation for the terrain. Each scene builds its presentation when it starts.
   In `Mars_Level1`, the `LandingGameplay` component supplies the player spawn,
   refill station, and pickup positions. Setup preserves the layout when rerun.
   If TextMeshPro Essential Resources are missing, setup imports Unity's
   bundled package and resumes automatically when the import finishes. The
   Console identifies individual missing assets or shaders and reports shader
   fallbacks.
4. Run **SecondEarth → Validate Project**. Check the Console for the validation
   message and for compilation warnings or errors.
5. With `MainMenu` open, press Play. Test the checklist below before merging.
   **SecondEarth → Rebuild Zone Layout** reruns generation and opens the landing
   scene. The route seed and landmark positions are in `MarsWorld.cs`.

For unattended generation and validation on an activated editor, run these from
the project root, replacing `/path/to/Unity`. The first command exits after
setup completes, including any deferred TMP import:

```bash
/path/to/Unity -batchmode -nographics -projectPath "$PWD" \
  -executeMethod SecondEarth.Editor.SecondEarthSetup.AutoSetupBatch \
  -logFile /tmp/second-earth-setup.log
/path/to/Unity -batchmode -nographics -quit -projectPath "$PWD" \
  -executeMethod SecondEarth.Editor.SecondEarthSetup.ValidateProject \
  -logFile /tmp/second-earth-validate.log
```

## Editor test checklist

1. At first launch, verify **Continue** is disabled. Confirm the buttons animate
   in, mouse hover plays a sound, and the rotating landscape shows Earth and its
   two companion sky objects. Check the menu at 16:9 and at a narrower aspect.
2. In **Settings**, change each slider, select a graphics tier, toggle
   fullscreen in a standalone build, and reopen the menu. Check sound levels and
   that options survive restarting the build. Verify **Credits** and **Back**.
3. Choose **New Game** and watch the entire intro. Verify the Earth card, both
   Voss lines, descent, hatch, and “Collect your gear” landing handoff. Repeat
   separately with Esc and with Space held for one second. Confirm that briefly
   tapping Space leaves the sequence running.
4. Return to the menu from the landing scene. **Continue** should now start the
   landing scene directly. Restart the build and verify the checkpoint persists.
5. Open `Cutscene_Ending` directly and press Play. Check the Voss recap and both
   navigation buttons. In a standalone build, also verify **Quit** from the menu.
6. Check the Console during each transition. Report any pink materials, missing
   glyphs, errors, or warnings before integrating the branch.


## Phase 2 Editor validation

Run these checks in **Unity 6000.6.0f1** after Git LFS has hydrated the project.
Keep the Phase 1 checklist above for menu, intro, ending and save regressions.

1. Run **Auto Setup Everything** twice, then **Validate Project**. The Console
   should have zero errors and warnings through import, generation, and Play
   Mode. Open `Mars_Level1` and check that there is one `LandingGameplay`
   component with six placements. Press Play and confirm one active camera,
   Audio Listener, player and HUD. Check world materials and weapon effects for
   pink surfaces.
2. From `MainMenu`, start a New Game and watch through the landing. Repeat using
   each skip control. Confirm the player spawns outside the lander, the cursor
   locks, health and oxygen start at 100, ammo starts at 30 / 90, and the
   objective reads **Collect your gear**. Return to the menu and check Continue.
3. On the flat trail, time a 20 m walk (5 s) and a 21 m sprint (3 s). Verify
   diagonal movement is normalized. Check mouse look, smooth turning, limb
   animation, Space jump, and C crouch. Test standing up under low cover and
   crossing the landing site's slopes. Orbit and aim with RMB next to basalt,
   the lander, a habitat and a steep slope. The view should pull inward in
   tight spaces and recover smoothly when clear.
4. Hold LMB and verify magazine decrement, rate limiting, tracer, muzzle flash,
   impact sparks, shot audio and recoil. Shoot a temporary collider with a
   component implementing `SecondEarth.Combat.IDamageable` that logs the
   incoming amount and returns true. Check for 18 damage and a hit marker on
   accepted hits. Place a rock between the rifle and the target and verify
   cover blocks the hit. Exhaust the magazine, press R, and check 30 rounds
   transfer from reserve after 1.25 s. Repeat with fewer than 30 reserve rounds
   and verify no fire during reload or at zero magazine.
5. Collect the three landing supplies with E. Confirm +30 reserve, +1 medkit,
   and +1 oxygen tank, along with a collect sound and pickup removal. Confirm
   the objective changes to **Explore Zone 1** and find one of each pickup type
   along the trail and in Zone 1. Check counters with Tab. At less than full
   oxygen, use F and verify +40 capped at 100. After taking damage, use Q
   and verify +35 HP capped at 100. Q and F should preserve the item when the
   corresponding stat is full.
6. Outside the safe station, measure the oxygen delta over 10 seconds of
   uninterrupted idle, walk, sprint, and continuous fire while moving. Expect
   approximately 2%, 4%, 8%, and 10% respectively. Firing counts as combat for
   one second after each shot. Below 25%, verify the red pulse and repeating
   beep. At zero, check that health falls by 5 HP/s. Enter the cyan station and
   verify +10%/s to 100% and that suffocation stops. Disable the runtime station
   component in the Inspector and confirm refill stops. Allow suffocation to
   kill the player and verify Game Over, blocked controls and checkpoint restart.
7. Press Esc during reload and while oxygen is low. Verify oxygen, health,
   reload, recoil, hit marker, shots and pickup animation freeze until Resume.
   Check Settings controls, Esc back from Settings, Resume, and Main Menu.
   Verify cursor state after each transition and that clicking Resume does
   not fire the rifle. Check the HUD at both 16:9 and a narrower aspect ratio.
8. Smoke-test a standalone desktop build through new game, landing, collection,
   combat, station refill, and the return to the main menu. Check the Player
   log for errors or warnings and verify visual effects survive shader stripping.

## Phase 3 Editor validation

Run these checks in **Unity 6000.6.0f1**. Run setup before entering Play Mode
on this branch. It generates the Scout and Warrior configs and creature material
under `Assets/SecondEarthGenerated/Enemies`, adds the Zone 1 layout to
`Mars_Level1`, and rebakes navigation using the same terrain, basalt, habitats
and lander colliders used in gameplay.

1. Run **Auto Setup Everything** twice and then **Validate Project**. Confirm
   zero errors and warnings. Open `Mars_Level1` and confirm one active
   `ZoneManager`, one `NavMeshSurface` using Physics Colliders, and one
   `Zone 1` hierarchy containing three Scout patrol groups, one Warrior
   group and the future capture marker. Confirm each group has three ordered
   waypoints. Change a Scout config value, rerun setup to confirm the value
   persists, then restore it. Confirm all six existing pickup placements remain.
   Delete one generated waypoint and clear one Scout route reference, then run
   setup twice again. Confirm the waypoint and reference return without
   duplicating the encounter. If a waypoint needs navigation repair, check the
   Console for its route, name, attempted position and resulting fallback.
2. Start from the menu, collect your gear, and follow the trail into Zone 1.
   Confirm three lean Scouts and one bulky Warrior, all with glowing eyes and
   animated limbs. Select a route or runtime enemy with Scene Gizmos enabled
   to inspect the patrol circuit, sight range, sight line and melee range.
   Display the baked NavMesh and confirm all four spawn points sit on it.
   Observe patrolling, chase with clear sight, and detours around basalt and the
   outpost approaches. Break line of sight or sprint out of range. Confirm the
   enemy searches its last seen position, then returns to its route. Confirm
   hiding behind a rock prevents initial detection.
3. Let each enemy land one hit. A Scout deals 8 HP, a Warrior deals 18 HP,
   and the Warrior has a longer wind-up and recovery. Verify the lunge, audio,
   red screen edges and directional indicator with hits from the front, side
   and rear. Dodge out of range, jump clear of reach, and move behind cover
   during a separate wind-up. Each out-of-reach or blocked strike should do
   zero damage. Esc should freeze patrol, wind-up, recovery and death effects
   until Resume. Check Game Over stops remaining enemies and that Restart
   Checkpoint restores the full encounter.
4. Fire through clear sight and into cover. Verify the hit marker, damage
   flash, hit audio, and floating health bar update only for an accepted
   enemy hit. A Scout takes three 18-damage shots and a Warrior takes six.
   Defeat an enemy mid-wind-up and verify it immediately loses navigation
   and its hitbox, then collapses, emits a burst and dissolves. Keep firing
   during the death effect and verify no extra hits or counts. Watch the
   counter while clearing the zone. It should progress from 4 to 0 and
   raise `Cleared` once. The next objective should direct the player to the capture tower.
5. In landing Play Mode, unlock Zone 1 and run **SecondEarth → Spawn Test Enemy** before clearing the encounter.
   Confirm a Test Scout appears on nearby unobstructed NavMesh. Defeat it
   and verify the zone count and clear event are unaffected. Try again near
   a rock or habitat wall and verify the debug menu finds open ground or
   declines the spawn. The command should be disabled outside landing Play Mode.
6. With the rifle idle and an enemy in pursuit, measure oxygen loss over
   ten seconds outside the refill station. Expect about 10%. After returning
   enemies disengage, verify the movement-dependent rates resume. Confirm
   oxygen refill, both consumables and the existing pickup controls still work.
   Clear the default encounter on a fresh run with the starting 30 / 90
   rounds and placed supplies. Fifteen landed shots are the theoretical
   minimum. Record actual ammo, health and oxygen remaining to assess balance.
7. Run the earlier Phase 1 and 2 regression checklists, then build and smoke
   test the landing flow on desktop. Check the Editor Console and Player log
   for zero errors or warnings. Confirm the creature dissolve, emission,
   death burst and HUD remain visible in the build at both 16:9 and a
   narrower aspect ratio.

## Phase 4 Editor validation

1. Open the project in Unity **6000.6.0f1** after `git lfs pull`. Run **SecondEarth → Auto Setup Everything** twice, then **Validate Project**. Check that the baked NavMesh connects the tower and Outpost A, that there is one marker for each of the tower, outpost and Zone 2 gate, and that the Console has no errors or warnings. The landing scene builds the tower, outpost and gates from these markers in Play Mode.
2. Start **New Game** from `MainMenu`. At the landing site, collect all three gear crates with **E**, move with **WASD**, aim with the right mouse button and refill at the landing station. Confirm the objective, distance marker, completion notice and Voss radio change as you advance. The Zone 1 gate opens after M0.
3. Follow the marker to the Zone 1 patrols. Leave one required enemy alive, approach the red tower and press **E**. Capture must remain blocked. Defeat the last Scout or Warrior and enter the yellow tower's radius. **E** now starts the 15-second capture. Step outside to reset it, then repeat and pause partway through. Resume and check that paused time did not count. Also verify that dying interrupts capture and retry returns to the arrival checkpoint.
4. Stay inside for the full 15 seconds. Confirm the green tower, human flag, Outpost A dome and refill, and open Zone 2 gate with its flag. The **Mission Complete** panel should show elapsed gameplay time and the required enemies defeated. **Continue exploring** resumes play. Enter Outpost A and verify it saves on entry. Capture rewards and the completion panel occur once per run.
5. Change health, oxygen, magazine, reserve and consumables before entering Outpost A. Check that **Restart Checkpoint**, **Retry from Checkpoint** and Main Menu **Continue** restore the stored values and outpost spawn. Oxygen may start refilling immediately at that spawn. The captured tower and open gate should persist, and defeated enemies and previously collected supplies should stay gone.
6. Repeat the Main Menu to capture flow in a standalone desktop build when the target module is available. Record results in [TEST_CHECKLIST.md](TEST_CHECKLIST.md).

## Phase 5 setup and verification

1. In Unity **6000.6.0f1**, run **SecondEarth → Auto Setup Everything** twice. Confirm it reuses the existing Mars Dusk volume components, scene entries, and placement markers. The new Mars Decoration layer is added to the first free user slot. Run **SecondEarth → Validate Project** and check the Console for missing references and shader errors.
2. Start from **MainMenu**. In **Mars_Level1**, check the warm sun and fog, cool shadows, dust trails and dust devils, and the field hangar, rover, wreck, cargo, survey stones, and Outpost A relay. Try both graphics tiers while paused, then resume and compare dust density, shadow range, and post-processing.
3. Run the Phase 5 checks in `TEST_CHECKLIST.md`. Repeat the Phase 4 mission and save checks to verify that the scenery does not block traversal, the camera, or the encounter.
4. With Windows Build Support installed, run **SecondEarth → Build Windows Player**. Open `Builds/Windows/SecondEarth.exe`, play from the menu through Mission Complete, then verify Continue and Quit.
