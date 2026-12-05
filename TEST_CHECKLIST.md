# Phase 4 test checklist

Use Unity 6000.6.0f1 and the procedure in [SETUP_STEPS.md](SETUP_STEPS.md). Start with a New Game for M0–M2. Use Continue for the saved-state checks.

| Check | Expected result | Unity result |
| --- | --- | --- |
| Auto Setup twice and Validate Project | One of each marker and runtime structure. Tower and Outpost A are on connected ground NavMesh. Console reports zero errors and warnings. | Pending |
| M0 Arrival | Three gear pickups, movement, aim and landing refill advance in order. Voss subtitles and radio blips follow each objective. Zone 1 unlocks once. | Pending |
| M1 First Contact | The regular Scout and Warrior deaths count once each. The distance marker points to a live encounter target, then to the control point. | Pending |
| Hostile and Ready tower | Press E in the radius with an enemy alive. The red tower refuses capture. After the last required enemy dies the tower turns yellow and E works in the radius. | Pending |
| Capture timer and radius | The ring and HUD progress fill during 15 gameplay seconds. Step out and re-enter. Progress stays reset until E is pressed again. | Pending |
| Pause and death during capture | Pause at partial progress for more than 15 real seconds. Capture, elapsed play time and oxygen stay fixed. Resume from the same progress. Death resets capture and opens Game Over. | Pending |
| Capture reward and later zone gate | The tower turns green, the human flag appears, Outpost A activates, and the Zone 2 flag and gate unlock once. The gate stops premature access before capture. | Pending |
| Mission Complete | The result shows gameplay time and encounter kills. Continue exploring resumes gameplay. Main Menu returns to the menu and retains the capture checkpoint. | Pending |
| Outpost A and JSON restore | Refills cap at 100. Capture registers the outpost checkpoint, and entering Outpost A saves current stats. Restart Checkpoint, Retry from Checkpoint and Continue restore position, health, oxygen, magazine, reserve and inventory. Captures and collected supply IDs persist with no repeated rewards or encounters. | Pending |
| Arrival checkpoint and legacy save | Before capture, restart restores a fresh arrival run. A Phase 1–3 arrival save loads with default inventory. New Game starts fresh. | Pending |
| Standalone desktop | Build with the desktop module and play from Main Menu to Mission Complete. Verify Continue, retry and exit. | Pending |

## Phase 5 polish

| Check | Expected result | Unity result |
| --- | --- | --- |
| Setup and validation | Run Auto Setup Everything twice, then Validate Project. No duplicate scene entries, placements, or volume components. Console has zero errors and warnings. | Pending |
| Landing and grading | Warm lighting, cool shadows, subtle fog and sun shimmer. Earth and two moons visible. No pink meshes or VFX. | Pending |
| Scenery and traversal | Hangar, rover, wreck, crates, barrels, lamps, alien stones, and outpost relay read clearly and leave mission paths traversable. | Pending |
| Graphics settings | Low tier reduces shadow distance and dust, disables landing post-processing, and culls decorative meshes sooner. Higher tier restores the full presentation. | Pending |
| HUD and panels | Bars track health and oxygen smoothly, the compass follows view heading, and the crosshair reacts to movement, aiming, and shots. Verify low-oxygen edges, hit direction, and Pause, Mission Complete, and Game Over layouts. | Pending |
| Capture and effects | Capture progress matches the world ring and resets when interrupted. Verify emissive states, capture burst, pickup burst, and enemy death effects. | Pending |
| Audio | Sand, rock, and metal sound distinct. Check weapon, reload, and enemy variants, gusts, radio static, oxygen beeps, tower hum, and music crossfades. Verify master, effects, and music settings at 0 and 100%. | Pending |
| Performance | Profile a Windows run on the target PC during the Zone 1 fight. Record hardware, resolution, quality tier, frame timings, and GC Alloc. Target 60 FPS. | Pending |

## Final submission checklist

- [ ] Capture gameplay screenshots from the running game showing MainMenu, the landing site, the Zone 1 fight, and Mission Complete or Outpost A.
- [ ] Record a short demo video from an actual session showing the intro, survival systems, combat, capture, and completion.
- [ ] Prepare the presentation with team credits, design goals, gameplay footage, and verified implementation results.
- [ ] Run Phases 4 and 5 locally and record actual results, Unity version, and test machine. Include Console and performance evidence.
- [ ] Build Windows x64 and test the packaged build from a clean start through Mission Complete, Continue, and a clean exit. Include the complete player folder.
- [ ] Submit the Unity source, README, and design document together with the build and captured evidence.
