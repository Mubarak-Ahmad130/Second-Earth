# Second Earth

Second Earth is a third-person sci-fi survival game set on Mars. Land with Commander Voss guiding you by radio, collect survival gear, fight the Scout and Warrior, and hold the Zone 1 tower to bring Outpost A online.

The semester build includes the intro cinematic, oxygen and inventory management, a shoulder camera and rifle, NavMesh enemies, territory capture, checkpoint saves, and a mission-complete screen. The game uses the Universal Render Pipeline and Unity’s new Input System.

## Controls

| Input | Action |
| --- | --- |
| W, A, S, D | Move |
| Mouse | Look and turn |
| Right mouse button | Aim |
| Left mouse button | Fire |
| Space | Jump |
| Shift | Sprint |
| C | Toggle crouch |
| R | Reload |
| E | Interact, collect supplies, or activate the tower |
| Q / F | Use a medkit / oxygen tank |
| Tab | Toggle inventory |
| Esc | Pause or resume |
| Esc or hold Space during the intro | Skip the cutscene |

## Run in Unity

1. Install **Unity 6000.6.0f1** through Unity Hub and activate your Unity license. Include Windows Build Support to make the submission build.
2. Run `git lfs install` and `git lfs pull` from the repository root. Open the project in Unity Hub and wait for package import and compilation.
3. Run **SecondEarth → Auto Setup Everything**, then **SecondEarth → Validate Project**. Open `Assets/SecondEarthGenerated/Scenes/MainMenu.unity` and press Play.
4. Use the graphics quality option in Settings to reduce post-processing, shadow distance, and dust density on weaker PCs.

## Build for Windows

Run **SecondEarth → Build Windows Player**. The Editor validates and builds the four campaign scenes in order for Windows x64. Launch `Builds/Windows/SecondEarth.exe` and keep the entire generated Windows folder together when packaging the build.

See [setup and editor checks](SETUP_STEPS.md) and the [submission checklist](TEST_CHECKLIST.md).

## Credits

Game by **Muhammad Amjad** and **Mubarak Ahmad** for **Game Development**, taught by **Dr. Muhammad Ibtisam Gul**.

All game art, audio, and models are procedurally generated. The project uses Unity’s built-in packages and bundled TextMeshPro resources for UI text.
