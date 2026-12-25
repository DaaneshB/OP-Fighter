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

## Phase 3: what was done

- `Core/Data/MoveData.cs` and `Box.cs`: a move file has total frames, any number of hits (active frames, hitbox,
  damage, chip, hitstun, blockstun, hitstop, knockback, guard mid/low/overhead/unblockable, knockdown), extra
  hurtboxes per frame range, or a throw (active frames, range, damage). Frames are 1-based; boxes are in pixels from
  the feet, facing right, and mirror with facing. Files load from `characters/<id>/moves/*.json` and are validated.
- Placeholder character: 10 moves (5L 5M 5H, 2L 2M 2H, jL jM jH, throw) and stand, crouch and air hurtboxes.
  5L is +4 on hit and +1 on block, so it links into itself.
- `Simulation/Combat.cs`:
  - Attacks start from idle, walk, crouch and landing; one air attack per jump. Lows are 2X, air normals are jX,
    and L + M on the ground is a throw.
  - Both fighters' hits are found before any are applied, so trades work. A struck thrower loses the throw; two
    throws at once cancel (a throw tech).
  - Blocking: hold back. Mids block either way, lows need down-back, overheads need standing back, no air block.
    Normals do no chip; specials and supers will (phase 5).
  - Damage scales 10% per earlier hit in the combo, down to 30%. The count resets when stun ends.
  - Hitstop freezes both fighters and the timer. Pushback slides the defender, or the attacker if the defender is
    in the corner.
  - A hit in the air pops the fighter up and they fall into a knockdown (40 frames, no hurtbox). Throws knock down;
    holding back swaps sides. Health at 0 sets the match to KO and stops the timer.
  - Moves and stun end at the end of the frame, so frame advantage is exact (blockstun 10 vs 9 recovery = +1).
- 150 core tests pass, including frame tests for hit, block, low, overhead, throw, back throw, hitstop, link
  scaling, knockdown, air hit, trade, KO and a determinism run.

Known gaps for later phases: after a KO the fighters can still move and hit (phase 6 adds rounds); no specials,
cancels, meter, parry or juggle limits yet (phase 5).

## Phase 4: what was done (code complete, browser check pending)

- `Game/Assets/Scripts` (assembly `OPFighter.Game`, references the core and the Input System):
  - `MatchRunner`: creates itself when any scene loads (no scene setup), loads the placeholder fighter, steps the core
    at a fixed 60 FPS with `FrameClock`, and resets 150 frames after a KO or time out (real rounds are phase 6).
  - `Stage` and `FighterView`: draws at 384x216 with whole-number scaling and letterboxing, through IMGUI so the
    placeholder doesn't depend on URP materials. Rectangles for fighters, a camera that follows the midpoint,
    and the hitbox display (blue hurtboxes, red active hitboxes, white pushbox, yellow foot anchor). F1 toggles it.
  - `Hud`: health bars, timer, combo counter, K.O. and TIME banners, controls line.
  - `PlayerInput`: P1 WASD + U I O (L M H) and J (S); P2 arrows + numpad 4 5 6 and numpad 0; gamepads with stick or
    d-pad, X Y RB = L M H and A = S. F5 resets.
  - `DebugBridge` + `Plugins/WebGL/DebugBridge.jslib`: publishes `window.opfState` (frame, phase, timer, hash, both
    fighters) every frame, and takes `SendMessage("MatchRunner", "DebugInput", "1 6L")` to drive a player.
- Data moved to `Game/Assets/Resources/Data` so the build can load it; the core tests read the same files.
- WebGL template `Assets/WebGLTemplates/OPFighter` (selected in ProjectSettings) exposes `window.unityInstance`.
- `Tests/Web/smoke.mjs`: Playwright test that loads the build, checks the timer runs, walks P1 in and lands a light.
  It runs in the WebGL workflow after the build. The harness itself was checked against a mock page.
- `Tests/Game.Compile`: CI compile check of the Unity scripts against UnityEngine 2021.3 reference assemblies and a
  small Input System stand-in. It catches typos and core mismatches, not Unity 6 specific problems.
- Core: `Combat.ActiveHitboxes` for the display. 151 core tests pass.

### Not verified yet

The Unity scripts have never been compiled by Unity itself, and the WebGL build and browser test have never run,
because the repository has no Unity license secrets yet. Phase 4's done test (DB plays on GitHub Pages, the
Playwright test lands a hit) is still open. Opening `Game/` in Unity 6000.6.12f1 and pressing Play is the quickest
way to find errors before the secrets exist.

## Phase 5: what was done

- Move data: specials have a `motion` (qcf, qcb, dp, charge) and a simplified `slot` (neutral, forward, back, down),
  optionally a `strength` so L/M/H versions can differ. `exOf` names the special an EX version replaces. Also
  `cancel` (none/special/super), `invulnerable` frames, `moveX` forward movement, `launch` on hits, `superFlash`,
  and a `projectile` block (spawn frame, offset, speed, life, box, hit count and interval, hit data).
- Placeholder fighter: fireball (QCF / S+6) with an EX version, invulnerable launching uppercut (DP / S+2),
  two-hit rush (QCB / S+4), charge low slide (charge / S+5) and a three-hit super (QCF QCF+S / S+H).
- `Combat`:
  - Specials and supers start from neutral or cancel a move that has made contact (normals marked `cancel:
    special` into specials and supers, specials into supers) up to 10 frames after its last active frame.
  - Special or super inputs entered during hitstop or the super flash are buffered for the first free frame.
  - Meter (0 to 100): +3 landing a normal, +4 a special, +1 when blocked, +2 taking a hit, +1 blocking,
    +2 starting a non-EX special (so whiffs build meter), +4 parrying. EX costs 50 (without 50 the plain version
    comes out), the super costs 100.
  - EX specials deal 20% more, simplified specials 20% less (applied to chip too); supers get neither.
  - Parry: a fresh tap of forward opens a 10-frame window for mids and overheads, a tap of down for lows. Then
    20 frames before another tap counts. A parry costs no health, freezes both fighters for 16 frames and frees the
    defender at once, so they act first. Projectiles can be parried. No air parry yet (stretch goal).
  - Juggles: launchers put a grounded fighter into the air; each air hit adds to the juggle count, and at the
    character's `juggleLimit` (default 3) further hits pass through.
- `Projectiles` and `Entity`: up to 8 entities in `MatchState`, spawned on a move's spawn frame, moved in step 7,
  removed offstage or when spent; opposing projectiles cancel. A projectile's owner is never pushed back.
- Super flash: `MatchState.FlashOwner` and a global freeze; the Unity view darkens the screen.
- Unity view: meter bars with the EX mark, projectiles, super-flash dimming. `DebugBridge` input lists
  (`"2 5*38,6,5"`) and a scripted parry in the browser smoke test (the same script is checked in the core).
- 179 core tests pass.

Not done in phase 5: air parry (stretch goal), guard-parry during blockstun, strength-specific specials in the
placeholder data, and hit sparks or screen shake (phase 13).

## Phase 6: what was done (core tested, Unity side not yet run)

- Rounds (`Match`): optional round intro (`MatchSettings.RoundIntroFrames`, 90 in the game, 0 in tests) when
  nobody can act; KO and time out award the round (double KO and equal-health time out give both players the
  round); 150 frames later the next round starts with full health and positions reset, meter kept; first to 2
  wins, both reaching 2 is a draw (`MatchState.Winner` 1, 2 or 3). No hits land outside the fight phase.
- Training (`Training.cs`, `MatchState.Training`): no timer or KOs, infinite health (refills when a combo ends),
  infinite meter, dummy modes (controlled by P2, stand, crouch, jump, block: holds back only while P1 attacks,
  crouching for lows), live frame data for P1's last move (startup, advantage on hit or block, combo damage),
  and `Match.ResetPositions` (middle or either corner).
- Controls (`Core/Input/ControlBindings.cs`) follow the
  [keyboard P1 / controller P2 plan](https://claude.ai/artifact/VcoPydDmKQh7w1ae513XXu): keyboard A (WASD, U I O,
  J, K throw, L super, Esc), keyboard B (arrows, numpad 4 5 6 0, 1 throw, 2 super, numpad Enter), controller
  (DB's PS5 DualSense layout: stick or d-pad, Square Triangle Circle = L M H, Cross = S, R1 throw, R2 super, Options). Rebinding, JSON save and load.
- Menu flow (`Core/Flow/FrontEnd.cs`, plain C# and tested): title (versus or training), device step (keyboard P1,
  first controller P2, keyboard B if there is none; a controller pressing Cross takes P2; left or right swaps sides),
  character select (5 roster slots, classic or simplified controls per player, training picks the dummy too),
  pause (resume, training options, controls, character select, title), results (rematch, character select,
  title), and a pause when a seated controller is unplugged until it returns or a keyboard takes over.
- Unity (`Scripts/`): `InputRouter` replaces `PlayerInput` (device seats, bindings saved in PlayerPrefs, menu
  buttons, remapping by pressing a key), `MenuView` draws the screens, the HUD gains round markers, round banners
  and the training panel, `MatchRunner` runs the flow. Roster slots without their own data use the placeholder.
- Browser test: starts a match through `DebugStartMatch`, waits out the round intro, adds a faked controller check
  for P2 (warning only, browser controller emulation is fragile) and a training check.
- 205 core tests pass; the Unity scripts pass the compile check (it caught a `Screen` name clash with Unity).

Not done: G14's controls display is the remapping list in the pause menu (no separate graphic), and versus
character select uses placeholder data for all 5 slots until phase 8 onward.

## Phase 7: art pipeline (stand-in art)

Built before Luffy's art exists, so the art can drop straight in. Details in [ART_PIPELINE.md](ART_PIPELINE.md).

- Format (`Core/Art/SpriteSet.cs`): one sheet per character plus `sprites.json` with cell rectangles, foot anchors
  and named animations (cell + duration per key, looping or not). `CheckAgainst` reports missing state animations
  and move animations whose length differs from the move.
- `SpritePicker` (Core) chooses the cell from the fighter state only (state, crouch flag, `StateFrame`), with
  fallbacks: crouching to standing, EX to normal, landing to crouch, anything else to idle.
- `tools/art/opf_art.py`: builds from frame folders or an Aseprite export (tags, `anchor` slices, ms timing),
  reads the magenta anchor pixel, trims, removes duplicate cells and packs a power-of-two sheet; checks alpha,
  colour count and palette, the anchor colour, missing animations and move timing; draws hitbox previews;
  draws stand-in mannequin frames timed from a character's move data (striking pose on exactly the active frames).
- Placeholder now ships stand-in sprites for all 16 states and 16 moves (1024x256 sheet, 58 cells).
- Unity: `SpriteLibrary` loads the sheet and JSON, `Stage.Sprite` draws a cell on its anchor (mirrored, clipped),
  `FighterView` draws sprites (box fallback without art), P2 gets a blue tint until palette swaps.
  `Editor/ArtImportSettings.cs` forces point filter, no mipmaps, no compression, no resize under `Resources/Art`.
- Tests: 212 core tests (7 new art tests) and 7 Python tests for the tool, both in CI, plus the art check.
  The editor script is compile-checked against a small UnityEditor stub.

Not done: Luffy's real art (waiting on DB's reference and sheets), palette swaps (phase 12), hit sparks and
effects.

## Phase 8: Luffy and Marineford (stand-in art)

- Luffy (`Resources/Data/characters/luffy/`, 21 moves, health 1000), from the requirements move table:
  normals with rubber-limb reach (5M, 5H, 2M, jM, jH reach far, recover slowly, and leave the stretched limb as a
  hurtbox until it snaps back), Gum-Gum Pistol in L, M and H ranges (QCF, S+forward), Gatling (QCB, S+back, 5 hits
  ending in a knockdown), Rocket (DP, S+down, invulnerable frames 1-5, launches), Whip (charge, S+neutral, low
  knockdown), a Gear Second EX form of each (one EX Pistol for all three strengths), and the Gigant Bazooka super
  (QCF QCF+S or S+H, 300 damage, invulnerable 1-16). Frame data and damage are first drafts for DB to play-test.
- Engine: EX lookup finds the EX of any strength of the same special; a special without an EX version no longer
  takes 50 meter when pressed with two buttons.
- Luffy has stand-in mannequin sprites timed from his moves. The roster's Luffy slot now uses his own data.
- Marineford stage system: `Core/Art/StageArt.cs` (layers with integer parallax, animation frames on the match
  clock, coverage check), `Scripts/StageView.cs` (draws back layers, then fighters, then foreground layers; the
  old plain stage if the art is missing), `Stage.Blit`. `opf_art.py stage` builds layers and checks widths and
  alpha; `--standin` draws 6 placeholder layers (sky, animated bay, fortress, plaza wall, floor, foreground chain).
- Hit effects and sound hooks (requirement P7): `FrameEvents` (Core) turns the difference between two frames into
  hit, block, parry, throw, super, KO and round-start events with contact points, so effects only read the game.
  `EffectsView` draws sparks sized by hit weight, block shards, the parry ring and flash, throw dust, the super
  background, the KO flash and screen shake (world only, not the HUD). `SoundHooks` plays `Resources/Audio/<cue>`
  when a clip exists; none are included yet.
- Tests: 236 core tests (14 Luffy, 4 stage, 6 events) and 9 Python tool tests.

Not done: Rocket stays on the ground (it launches, but Luffy does not rise with it; a rising move needs vertical
move steps, worth adding with Sanji's Sky Walk), alternate palette for mirror matches (P2 tint for now), the sound clips themselves, sprite-based effects.

## Running the core tests

```
dotnet test Tests/Core.Tests
```

Requires the .NET 8 SDK. No Unity install needed.

## Open items for DB

1. Done 2026-12-25: Unity secrets added, and the WebGL build plus browser smoke test pass on main.
2. Play the browser build (GitHub Pages, if Settings > Pages > Source is GitHub Actions) or press Play in Unity,
   and send a yes or a list of fixes.
3. Open each phase's PR straight into main (the stacked PRs 2-8 merged into each other and needed PR 9).

## Next step

DB play-tests Luffy on Marineford (browser build or Unity) and sends tuning notes. Art drops in whenever it is
ready (ART_PIPELINE.md). Then phase 9 (Zoro: sword hitboxes, wrap-around dash). Effects and sound hooks, the URP
switch and a Windows CI build can fill any session that waits on art.
