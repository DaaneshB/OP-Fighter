# Build progress

Planning docs (source of truth for scope and design):
- Research plan: https://claude.ai/artifact/8p7QBQrEvfsgBMvxdfs7sz
- Requirements and scope: https://claude.ai/artifact/VCHAtuADQb9kQMY55DKKZX
- Architecture: https://claude.ai/artifact/T9xSG8zsysiPfevguen3sQ
- Phased build plan: https://claude.ai/artifact/SN5YLouwaw2N2gMSM3RppF

## Phase status

| Phase | Status |
| --- | --- |
| 0. Foundation | Done |
| 1. Core loop and input | In review |
| 2. Movement | In review |
| 3. Combat basics | Not started |
| 4. First playable | Not started |
| 5. SF3 systems | Not started |
| 6. Match flow and training | Not started |
| 7. Art pipeline (Luffy) | Not started |
| 8. Luffy and Marineford | Not started |
| 9. Zoro | Not started |
| 10. Sanji | Not started |
| 11. Buggy | Not started |
| 12. Enel | Not started |
| 13. Polish and release | Not started |

## Phase 0: what was done

- `Game/` is the Unity project folder. It holds only what Unity can't generate itself:
  the simulation core in `Game/Assets/Core` (an assembly with no Unity references) and a minimal `Packages/manifest.json`.
- `Tests/Core.Tests` is an xUnit project that compiles the same `Game/Assets/Core/**/*.cs` files. 22 tests:
  constants, the fixed-step `FrameClock`, the `StateHash` used for determinism checks, and guards that the core
  never references UnityEngine or uses floating point.
- CI: `core-tests.yml` runs on every push and pull request. `webgl.yml` builds the browser version with GameCI
  and deploys it to GitHub Pages, and skips itself until the Unity setup below is done.

- DB opened the project in Unity 6000.6.12f1 and installed URP, Input System, 2D Sprite and 2D Pixel Perfect.
  Claude committed the generated files, renamed the default scene to `Assets/Scenes/Boot.unity`, added it to the
  build list, and set WebGL compression to Disabled.

## One-time setup for DB (done except step 7)

Claude can't run the Unity editor, so these steps generate Unity's own project files.

1. Pull the `phase-0-foundation` branch (or `main` after merging).
2. In Unity Hub: **Add > Add project from disk**, pick the `Game` folder, choose Unity 6.6 (6000.6.12f1).
3. Once it opens, in **Window > Package Manager > Unity Registry**, install:
   - Universal RP
   - Input System (say **Yes** when asked to restart and enable the new input backend)
   - 2D Sprite
   - 2D Pixel Perfect
4. In **Edit > Project Settings > Player > Web > Publishing Settings**, set **Compression Format** to **Disabled**
   (GitHub Pages can't serve Unity's compressed files without extra headers).
5. In **File > Build Profiles**, switch the platform to **Web** (install the Web module in Unity Hub if asked).
6. Save, close Unity, and commit everything Unity created under `Game/` (`Packages/`, `ProjectSettings/`, and the
   new `.meta` files). The `.gitignore` already excludes `Library/`, `Temp/` and `Logs/`.
7. For the browser build (needed by phase 4): add the repository secrets `UNITY_LICENSE`, `UNITY_EMAIL` and
   `UNITY_PASSWORD` as described in https://game.ci/docs/github/activation, and set
   **Settings > Pages > Source** to **GitHub Actions**.

## Phase 1: what was done

- `Core/Input`: 8-bit `FrameInput` (4 directions, L M H S), numpad conversion relative to facing (left + right cancel),
  a 60-frame `InputBuffer` with press detection, and `MotionDetector` for QCF, QCB, DP, charge and double QCF.
  Motions are matched on direction changes, newest first; cardinal steps also accept the neighbouring diagonals.
  All windows live in `InputWindows` (QCF/QCB 12, DP 14, double QCF 20, charge 40 held + 10 release, button pairs 3).
- `CommandReader`: one command per frame with priority super, DP, QCF, QCB, charge, then normals. EX = two attack
  buttons within 3 frames. Simplified controls: S + direction picks one of 4 specials, S + H is the super,
  S + L + M is the EX version, and motions and normals still work.
- `Core/Simulation`: `FighterState` (plain struct), `MatchState` (copy with `CopyFrom`/`Clone`, `ComputeHash`), and
  `Match.Step` with the 10-step frame order. Steps 4 to 9 are placeholders for phases 2, 3 and 5.
  Global freezes stop the timer but still buffer input. Round timer runs out after 99 seconds.
- 100 core tests pass, including determinism (3,000 random frames hash the same twice) and save/resume.

Decision: the architecture doc called for one copyable struct; C# 9 structs can't hold fixed arrays without
`unsafe`, so `MatchState` is a class with an explicit `CopyFrom`. Same effect, tested by the save/resume test.

## Phase 2: what was done

- `Core/Data/Json.cs`: a small dependency-free JSON reader. Whole numbers only, so a fraction in a data file is a
  load error with its line number, never a silent float.
- `Core/Data/CharacterData.cs` and `Data/characters/placeholder/character.json`: health, walk speeds, dashes,
  jump (startup, velocity, gravity, forward and back speed, landing) and pushbox sizes, validated on load.
- Movement states (`StateIds`): idle, walk forward and back, crouch, jump start, air, landing, forward and back dash.
  Dashes are a double tap within 12 frames. Jump direction is locked at take-off.
- `Pushing`: walls at 288 px from centre (Marineford is 576 px wide), pushboxes that never overlap (a cornered
  fighter makes the other one absorb the push), a 320 px maximum spread so both fit on screen, and facing that
  switches only when a fighter is grounded and free to turn. In the air the pushbox is raised so jumps can cross over.
- `Match` now takes each player's `CharacterData`; health comes from the data file.
- 127 core tests pass, including jump arcs, walls, corner pushing, crossing over and 5,000 random frames twice.

## Running the core tests

```
dotnet test Tests/Core.Tests
```

Requires the .NET 8 SDK. No Unity install needed.

## Next step

Phase 3 (combat basics): move files with hitboxes and hurtboxes, hit and block, hitstun, blockstun, hitstop,
damage scaling, knockdown, throws, high and low guard. Write the frame tests first.
