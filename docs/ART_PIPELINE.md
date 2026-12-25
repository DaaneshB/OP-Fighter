# Art pipeline

How character art gets from an image editor into the game. The stand-in mannequin in
`Art/characters/placeholder/` goes through exactly this path, so the steps below are tested end to end.

## Where files go

| Path | What | Who edits it |
| --- | --- | --- |
| `Art/characters/<id>/frames/<animation>/<nn>.png` | source frames, one PNG per drawing | you |
| `Art/characters/<id>/anims.json` | timing and looping per animation | you |
| `Art/characters/<id>/palette.json` | colour limit and (optionally) the exact palette | you |
| `Game/Assets/Resources/Art/characters/<id>/sheet.png` + `sprites.json` | what the game loads | the tool, never by hand |

`<id>` is the character's data id: `luffy`, `zoro`, `sanji`, `buggy`, `enel`. `Art/` sits outside Unity on
purpose, so source frames are not imported into the build.

## Drawing rules

- **Size.** The screen is 384x216. The requirements ask for fighters about 100 to 120 px tall; the stand-ins are
  about 85 and Luffy's boxes are set for that, so they get scaled to match when his real art arrives. Draw at 1x.
- **Facing right.** Draw every frame facing right. The game mirrors it for the other side.
- **Foot anchor.** Put one pure magenta pixel (`#FF00FF`) where the fighter's feet meet the floor, centred
  between the feet when standing. The tool reads it and erases it. Keep it in the same spot on the body between
  frames, or the character will slide. In Aseprite you can use a slice named `anchor` with a pivot instead.
- **Hard pixels.** Alpha must be 0 or 255. Turn off anti-aliasing and soft brushes. AI-made frames almost always
  need a clean-up pass: reduce to the palette and remove the soft edge pixels.
- **Palette.** At most 32 colours per character by default (`maxColors` in `palette.json`). List the colours in
  `palette.json` to have the check catch strays. A fixed palette is also what palette swaps (phase 12) build on.

## Animations

Name the folders (or Aseprite tags) exactly as below. Anything missing shows `idle`, and the check lists it.

- States, looping: `idle`, `walk_forward`, `walk_back`, `crouch`, `air`.
- States, played once: `jump_start`, `landing`, `dash_forward`, `dash_back`, `hitstun`, `crouch_hitstun`,
  `blockstun`, `crouch_blockstun`, `air_hit`, `knockdown`, `thrown`. Crouching ones fall back to the standing one.
- Moves: one per move file id (`stand_light`, `crouch_heavy`, `jump_medium`, `throw`, each special and the super).
  An EX special without its own art uses the normal version.

**Move timing must match the move data exactly.** If `stand_heavy` lasts 32 frames with hits active on 9 to 12,
its animation's durations must add up to 32, and the striking drawing should be on screen from frame 9 to 12.
The tool refuses to pass a mismatch. `anims.json` example:

```json
{
  "idle":        { "loop": true, "durations": [10, 10, 10, 10] },
  "stand_heavy": { "durations": [4, 4, 4, 10, 10] }
}
```

`"duration": 4` (one number) applies to every frame of that animation.

## Commands

Needs Python 3 with Pillow (`pip install pillow`).

```
python tools/art/opf_art.py build luffy        # pack frames/ into the game's sheet.png + sprites.json, then check
python tools/art/opf_art.py build luffy --aseprite Art/characters/luffy/luffy.json   # from an Aseprite export
python tools/art/opf_art.py check luffy        # re-run the checks only
python tools/art/opf_art.py preview luffy all  # build/previews/luffy_<move>.png, hitboxes over each drawing
python tools/art/opf_art.py standin luffy      # mannequin frames timed from luffy's moves, to start from
```

Aseprite export (File > Export Sprite Sheet): Output > JSON Data, Array, with Tags and Slices ticked. Frame
durations in ms become game frames at 60 fps; `anims.json` can override them.

The preview is how to line art and boxes up. Blue is the hurtbox, red the active hitbox, yellow the foot anchor.
If a fist is drawn past the red box, either redraw it or move the box in the move file. Changing a box changes
the game, so it goes with a test.

## Stages

Stage art lives in `Art/stages/<id>/`: one PNG per layer plus `stage.json` listing them back to front.

```json
{ "id": "marineford", "name": "Marineford", "layers": [
  { "image": "sky.png", "parallax": 0, "top": 0 },
  { "image": "bay.png", "parallax": 15, "top": 104, "frames": 4, "frameDuration": 12 },
  { "image": "plaza_floor.png", "parallax": 100, "top": 188 },
  { "image": "foreground.png", "parallax": 130, "top": 202, "foreground": true } ] }
```

- **parallax** is how far the layer moves per 100 px of camera: 0 for the sky, 100 for the floor the fighters
  stand on, above 100 for a foreground layer drawn over the fighters (keep those low on the screen).
- **top** is the screen row of the layer's top edge. The fighters' feet are on row 192 (24 px above the bottom).
- **Width.** The camera travels 96 px each way, so a layer must be at least `384 + 1.92 × parallax` px wide:
  384 for the sky, 413 at 15, 576 for the floor. The build reports layers that are too narrow.
- **Animation.** Put the frames side by side in one PNG and set `frames` and `frameDuration` (game frames each).
  The water, flags or crowd then move in step with the match clock.
- Same hard-pixel rule as characters: alpha 0 or 255. No colour limit.

For Marineford (requirement P4: the plaza, the fortress and the bay, a screen and a half wide), the placeholder
has 6 layers: sky, bay (animated), fortress, plaza wall, plaza floor and a foreground chain. Replace any of them
with the same file name, or change `stage.json`, then run:

```
python tools/art/opf_art.py stage marineford            # build into Resources/Art/stages/marineford/ and check
python tools/art/opf_art.py stage marineford --standin  # redraw the placeholder layers first
```

## Effects and sounds

Effects come from frame events (`Core/Presentation/FrameEvents.cs`), which compare each frame with the one before:
hit (light, medium or heavy, at the point where the boxes overlap), block, parry, throw, super flash, KO and the
start of each round. `Scripts/EffectsView.cs` draws them as simple pixel shapes: hit sparks, block shards, a
parry ring and blue flash, throw dust, the super background with speed lines, a white flash on KO, and screen
shake on medium and heavy hits and on KO. Sprite effects can replace the shapes later without touching the game.

Sounds: put a clip named after its cue in `Game/Assets/Resources/Audio/` (`.wav` or `.ogg`) and it plays:
`hit_light`, `hit_medium`, `hit_heavy`, `block`, `parry`, `throw`, `super`, `ko`, `fight`. A missing clip is
skipped, so they can be added one at a time. Requirement P9: free-license sound effects only, no voice clips.

## In the game

`SpritePicker` (Core) picks the drawing from the simulation state alone, so replays and rollback always show what
was simulated and nothing in the art can change the game. Unity draws the cell with point filtering at whole-number
scale. `Editor/ArtImportSettings.cs` forces those import settings (no mipmaps, no compression, no resize) on
anything under `Resources/Art`. The hitbox display draws on top of the sprites.
