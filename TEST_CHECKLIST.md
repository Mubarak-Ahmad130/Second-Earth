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
