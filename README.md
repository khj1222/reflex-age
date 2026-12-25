# Reflex Age

**Five 10-second reflex tests. One minute. How old are your hands?**

A walk-up mini game for an esports booth, made for the Cloud9 × JetBrains *Sky's The Limit* hackathon
(Category 3, Event Mini Game). Mouse only, about one minute per player, and an offline daily leaderboard
that keeps the line coming back.

![Title screen with today's top 10](docs/title.png)

![Result screen](docs/result.png)

## The five tests
| # | test | what it measures |
|---|---|---|
| 1 | **GO!** Wait for green, then click (3 tries, the median time counts; false starts cost points and repeat the try) | reaction time |
| 2 | **FLICK** Hit 8 targets as fast as you can | aim speed |
| 3 | **FAKE-OUT** Click green circles, never the red squares | self-control under speed |
| 4 | **TIMING** Stop the sliding bar on the gold line (it gets faster) | timing precision |
| 5 | **SPOT IT** Find the one tile with a different shade | visual search |

Your five scores become a 0–1000 score and a just-for-fun **reflex age** (`18 + (1 − mean) × 45`).
It is shown on an illustrative curve that stays flat until 24, after Thompson, Blair & Henrey (2014),
*Over the Hill at 24: Persistent Age-Related Cognitive-Motor Decline in Reaction Times in an Ecologically Valid Video Game Task Begins in Early Adulthood*,
PLOS ONE 9(4): e94215. **This is entertainment, not a medical or real-age test**, and the game says so on screen.

![The five tests](docs/tests.png)

## Built for a booth
- **No tutorial needed.** Each test explains itself in one line, and there is nothing to hand over but a mouse.
- **Fast turnover.** 41–61 s of tests plus the result. After the score is saved, the game returns to the title after 8 s or on a click.
  If nobody enters initials, the result saves itself after 40 s (as "AAA" or whatever was typed).
- **Walk-away safe.** FLICK and SPOT IT end after 15 s, and unhit targets and tiles count as misses.
  An unfinished run with no click for 20 s goes back to the title without saving.
- **A reason to come back.** Today's top 10 and "TODAY'S BEST … can you beat it?" are on the title screen, and beating it gets a "NEW #1 TODAY!" moment.
- **Attract mode.** The sky backdrop keeps moving while nobody is playing.
- **Offline.** Scores are a JSON file on disk with no network. Staff quit by holding Esc for 1.5 s.
- **No third-party assets.** Every in-game visual and sound is generated from code at runtime, and the build script draws the app icon. There is no Riot or Cloud9 art, logo or data.
  Text uses Bahnschrift, which ships with Windows 10/11 and is loaded from the system at runtime (nothing is bundled);
  it falls back to Segoe UI, then to Unity's default font.

## Play it (Windows 10/11, x64)
1. Download `ReflexAge-win64.zip` from [Releases](../../releases).
2. Unzip and run `Reflex.exe`. It runs full-screen and scales its 16:9 layout to fit the display.
3. Click to start. Enter initials with the +/− buttons or the keyboard, then Enter.

Leaderboard file: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Reflex\leaderboard.json`. Override it with `-board <path>`.

## Build from source
Unity **6000.6.10f1** (6.6), built-in render pipeline. Open this folder in Unity, then use menu **Reflex → Build Windows**. Or from the command line:
```
Unity -batchmode -nographics -projectPath . -executeMethod Reflex.EditorTools.BuildScript.BuildWindows -quit
```
The output is `Build/Win/Reflex.exe`. The scene is empty because the game builds itself at runtime (`Assets/Scripts/Reflex.cs`).

## Headless bot players (balance and soak testing)
```
Reflex.exe -batchmode -nographics -autoplay 8 -bot avg -speed 30 -seed 1 -board tmp.json -logFile out.log
```
Use `pro` or `slow` instead of `avg` for the other profiles.
Simulated players with different reaction, aim and accuracy profiles play full runs much faster than real time (`-speed 30` runs 30 simulation steps per frame).
Each run logs one `[ROUND]` line: score, reflex age, length, the result of each test, and managed memory.
`-batchmode` skips drawing, so to exercise the UI too, run the same command without `-batchmode -nographics`.

Screenshots without a visible window: add `-shots <dir>` (forces 1× speed). The game draws its UI into an
off-screen texture and saves the title, each test intro and test, the result and the leaderboard as PNG files.
This needs a graphics device, so run it windowed. `tools/hidden-desktop.ps1 -Exe <path to Reflex.exe> -ArgLine "..."`
runs it on a separate, never-shown Windows desktop so no window appears.
Latest check (v0.3.1, 8 rounds per profile, seed 1, speed 30): pro age 20–23 in 41–46 s, avg age 29–35 in 45–53 s,
slow age 46–54 in 54–61 s, 0 exceptions.
Memory stayed flat at about 0.6 MB.

## How it was made
- v0.1.0–v0.2.0 were written with Claude Code in a terminal, outside a JetBrains IDE.
- From v0.3.0 the project is developed in JetBrains Rider. Unity's external script editor is Rider
  (`com.unity.ide.rider` 3.1.1), and the Rider project files (`.idea`) are committed.
- The booth walk-away fix in v0.3.0 was made by Claude Code running as the agent in JetBrains Air inside Rider,
  from one prompt. The diff was reviewed in Air before commits `ddb39e6` and `c75e343`.
- v0.3.1 fixed the missing sound (`dd25ab4`, no AudioListener) and made the generated sound effects softer (`fa41674`). Both were made with the Air agent in Rider.
- The README updates were also made with the Air agent in Rider.

## License
[MIT](LICENSE)
