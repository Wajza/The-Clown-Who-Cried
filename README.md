# The Clown Who Cried

A 2D platformer made in Unity. In Tumbleton, a town of clowns, nobody has cried in a hundred years and the word for sadness has been forgotten. One morning Pip wakes up with a tear that won't wipe away. To understand it, she sets off to find the torn pages of an old book, earning a new ability with each task and facing Grand Jester Chortle in the Laugh Tower.

**▶ Play it in your browser:** [The Clown Who Cried on Unity Play](https://play.unity.com/en/games/e31d1144-ad83-414e-82d4-0e443815c874/the-clown-who-cried) · [Screenshots](https://drive.google.com/drive/folders/1I5zfHjFneqQm34SxLr4eYmxxQoISN4Sb?usp=sharing)

SWE 402 team project · **Phase 3: final build** (demo chapter 1) · [Final report](docs/phase3/final_report.md)

---

## The demo

The demo runs from the **Title** screen to the **End of Demo** screen in one go:

1. **Story intro.** A storybook tells how the Carnival Kingdom lost its colour: the Star Circus lantern, the Weeping, the Vow of Joy and the torn pages. Press Esc twice to skip.
2. **Tumbleton prologue.** Look in the mirror, then help the townsfolk. Each one teaches an ability: **Dash** (Officer Honk), **Star Coins** (Balloon Betty), the **Mallet** (Old Tumbles). Dr. Pennywhistle reads page 1 of the book and teaches **Tear Burst**.
3. **Train map.** Take the train to Wonderwick.
4. **Wonderwick.** The hub doors open one after another: a timed delivery, a mirror maze solved with **Blue Sight**, a Ferris wheel and coaster challenge (**Juggle Shot**), and a rhythm audition.
5. **Boss: Grand Jester Chortle.** Three phases: pie volleys, then clones you find with Blue Sight, then bombs that only Tear Burst can stop. He cries, and gives up page 2.

Progress saves automatically on every scene change. **Continue** on the Title screen picks up where you left off.

## Controls

| Action | Keyboard and mouse | Gamepad |
|--------|--------------------|---------|
| Move | WASD / arrow keys | Left stick |
| Jump (hold for higher) | Space | A / South |
| Dash | Left Shift | Right bumper |
| Mallet swing (hold Down in the air to pogo) | K / right mouse | X / West |
| Throw Star Coin | J / left mouse | Right trigger |
| Tear Burst (when the gauge is full) | E | Y / North |
| Blue Sight (hold) | Q | Left trigger |
| Interact / talk | F | B / East |
| Next line | Space / Enter / F | A / South |
| Journal | Tab | Select |
| Pause | Esc | Start |

Abilities stay locked until the story gives them to you. When a character teaches you one, a card beside them shows the key and the button. **Pause > Controls** always lists the current bindings.

## Running and building

**Play:** use the Unity Play link above, or the Windows build from the [GitHub Releases](https://github.com/Wajza/The-Clown-Who-Cried/releases) page.

**Open the project:**
1. Install **Unity 6000.5.9f1** (with URP 2D) through Unity Hub.
2. Clone this repository and open the folder in Unity Hub.
3. Open `Assets/Scenes/Title.unity` and press Play.

**Build:**
- **Windows:** `Tools > Clown Who Cried > Build > Windows (64-bit)` → `Builds/Windows/TheClownWhoCried.exe`
- **Mac:** add *Mac Build Support (Mono)* in Unity Hub, then `Tools > Clown Who Cried > Build > Mac`
- **Web:** the build profile `Assets/Settings/Build Profiles/Web.asset`
- **Smoke test** of a Windows build: `TheClownWhoCried.exe -batchmode -nographics -smoketest -logFile smoketest.log`. The log should end with `SMOKETEST PASS`.

Only the Title screen, the story intro, the 10 levels and End of Demo go into the build. Test scenes and test data are left out automatically.

**Tests:** the 11 scenes in `Assets/Scenes/Tests` play through the real systems (movement, combat, dialogue, tasks, UI, levels, cutscenes, audio) and write their results to `Logs/*TestResults.txt`. Run them from `Tools > Clown Who Cried > Tests`, or from the command line with `Unity.exe -batchmode -projectPath . -executeMethod TestRunner.RunFromCommandLine -testScene CoreTest_A` (exit code 0 = all passed). Latest run (Dec 9): **10/10 suites, 582 checks, all passing.**

**F12** saves a screenshot in Play Mode (editor only).

## Project layout

| Folder | What it holds |
|--------|---------------|
| `Assets/Scripts` | Game code: player, combat, enemies, boss, core, dialogue, tasks, UI, feel/VFX, cutscenes, tests |
| `Assets/Scenes` | Title, `Levels/` (StoryIntro, Tumbleton, Wonderwick, ChortleArena, EndOfDemo…) and `Tests/` |
| `Assets/Prefabs` | Player, combat, pickups, enemies, boss, effects |
| `Assets/Art` | Characters and animation, backgrounds, props, UI theme, story pictures and the intro shader |
| `Assets/Audio` | Music (`Music/`) and sound effects (`Sfx/`) |
| `Assets/Data`, `Assets/Resources` | Dialogue, tasks, journal pages, the sound library and game settings (ScriptableObjects) |
| `docs/phase2`, `docs/phase3` | Checkpoint report, playtests, and the final report |

## Known issues

- A few objects still have no final art: some doors (Tumbleton, W2–W4), walls in Tumbleton and the hub, and the Ferris wheel's hub and bases.
- The difficulty setting exists in code but has no menu option yet.
- The world doesn't regain its colour yet, because the demo has only one boss.
- Sprites are imported uncompressed; compression and sprite atlases are the next optimisation.

See the [final report](docs/phase3/final_report.md) for the full bug log, performance notes and postmortem.

## Team

| Member | Area |
|--------|------|
| Wajd Alghamdi | Player, combat, enemies, boss, game feel, camera, integration and polish |
| Sarah Almas | Core systems: save, scenes, dialogue, tasks, UI, levels, cutscenes, audio, build and tests |
| Dana Alyahya | Character art and animation, environment art |
