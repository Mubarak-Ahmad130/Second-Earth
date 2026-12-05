# Second Earth · Phase 1

This branch establishes the main menu, intro, landing handoff, and ending scene. The
landing scene currently displays the first objective and records an arrival
checkpoint. Player controls, equipment collection, combat, and capture are later
milestones.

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
