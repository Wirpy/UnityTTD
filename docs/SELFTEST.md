# Self-test

One command builds the game, runs it without you, and prints a one-page summary. Run it in PowerShell from the project folder:

```
powershell -ExecutionPolicy Bypass -File tools\selftest.ps1
```

It does five things:

1. **Builds** a Windows player from a copy of the project, so an open editor is left alone, and lists only the errors.
2. **Times frames** on a fixed 256 and 2048 map: near, middle, far, wide, the whole map and panning. A view is `SLOW` if the middle frame is a tenth (and 0.5 ms) slower than the baseline, or the slowest 1% a third (and 2 ms).
3. **Takes the same pictures** each time and marks the ones that changed. Before, after and marked pictures are put in `changed`.
4. **Plays scenarios**: rail and road dragged over a hill, a train between two stations, a bus between two stops, and saving and loading. They use the commands the tools use; no mouse is moved, so clicking and the toolbars are not tested.
5. **Stops itself** if it hangs: the game after 5 minutes without progress, the build after 40 minutes, the run after 20.

The game runs on a hidden desktop. The first build takes the longest, as Unity imports everything.

| Option | What it does |
| --- | --- |
| `-Only scenarios` (or `frames`, `pictures`) | Runs only that part |
| `-NoBuild` | Uses the player built last time |
| `-Accept` | Makes this run the baseline, for when a change was meant |
| `-Visible` | Shows the game's window |
| `-Unity path` | Where `Unity.exe` is, if not in Unity Hub's folder |

## Speed with many vehicles

Double-click `tools\speedtest.cmd`. It builds the game, times it with 1,000, 5,000 and 10,000 vehicles and copies a short result to the clipboard. It takes a while, mostly at 10,000. It is the same as `tools\selftest.ps1 -Only vehicles`, and is not part of the ordinary run.

Four in five vehicles are buses, eight to a road, and the rest are trains, one to a line, on a 1024 map (`Assets/UnityTTD/Core/SelfTest/SpeedTestFleet.cs`). Ships, aircraft, signals, junctions and hills are left out. For the game step, `whole` is split into `trains`, `road` (road vehicles) and `rest`. On screen, `paused` is the drawing alone, `running` includes the game steps, `updates` is the part of a frame spent updating what is drawn, and `speed` is how fast the game ran when asked for normal speed. Numbers only compare on the same computer.

Everything is kept in `%LOCALAPPDATA%\UnityTTD-selftest`: `last\summary.txt` and the logs, and `baseline`. The first run saves its own results as the baseline. Frame times only compare on the same computer with nothing else busy.

A new scenario goes in `Assets/UnityTTD/Core/SelfTest/SelfTestScenarios.cs`; the ordinary tests run it too (`dotnet test tools/CoreTests`).
