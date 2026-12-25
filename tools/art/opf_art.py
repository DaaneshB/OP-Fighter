#!/usr/bin/env python3
"""OP Fighter art pipeline: turns animation frames into the sheet.png + sprites.json the game loads.

Source art lives outside Unity, in Art/characters/<id>/, as either
  * frames/<animation>/<nn>.png plus anims.json (timing and looping), or
  * an Aseprite export: sheet .png plus its JSON data (--format json-array --list-tags --list-slices).

Every frame needs a foot anchor, the point that sits on the fighter's position. Mark it with a single pure magenta
(#FF00FF) pixel, which the importer removes, or with an Aseprite slice named "anchor" whose pivot is the point.
Frames with neither use the bottom-centre of their opaque pixels, and the importer warns.

Commands (run with --help for options):
  build    pack frames into Game/Assets/Resources/Art/characters/<id>/ and check them
  check    check built sprites against the palette rules and the character's move timings
  preview  draw a move's frames with its hurtboxes and hitboxes over them
  standin  draw stand-in mannequin frames for a character, timed from its move data
  stage    build a stage's parallax layers (--standin draws placeholder Marineford layers first)
"""
import argparse
import hashlib
import json
import math
import os
import sys

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MARKER = (255, 0, 255)
SHEET_MAX_WIDTH = 1024
PADDING = 1

# Mirrors Core/Art/SpritePicker.StateAnimations. These loop by default; everything else plays once.
STATE_ANIMATIONS = [
    "idle", "walk_forward", "walk_back", "crouch", "jump_start", "air", "landing", "dash_forward", "dash_back",
    "hitstun", "crouch_hitstun", "blockstun", "crouch_blockstun", "air_hit", "knockdown", "thrown",
]
LOOPING = {"idle", "walk_forward", "walk_back", "crouch", "air"}


def art_dir(char):
    return os.path.join(ROOT, "Art", "characters", char)


def out_dir(char):
    return os.path.join(ROOT, "Game", "Assets", "Resources", "Art", "characters", char)


def data_dir(char):
    return os.path.join(ROOT, "Game", "Assets", "Resources", "Data", "characters", char)


# ----------------------------------------------------------------------------------------------------- frames

class Frame:
    """One animation frame: an RGBA image and its foot anchor (pixels from the image's top-left)."""

    def __init__(self, name, image, anchor=None):
        self.name = name
        self.image = image.convert("RGBA")
        self.anchor = anchor
        self.warnings = []

    def find_anchor(self):
        """Uses (and erases) a magenta marker pixel, else the bottom-centre of the opaque pixels."""
        px = self.image.load()
        w, h = self.image.size
        found = [(x, y) for y in range(h) for x in range(w) if px[x, y][3] > 0 and px[x, y][:3] == MARKER]
        for x, y in found:
            px[x, y] = (0, 0, 0, 0)
        if len(found) > 1:
            self.warnings.append(f"{self.name}: {len(found)} anchor pixels, using the first")
        if self.anchor is None and found:
            self.anchor = found[0]
        if self.anchor is None:
            box = self.image.getbbox()
            if box is None:
                self.anchor = (w // 2, h - 1)
            else:
                self.anchor = ((box[0] + box[2]) // 2, box[3] - 1)
            self.warnings.append(f"{self.name}: no anchor marker, using the bottom centre {self.anchor}")

    def trimmed(self):
        """The frame cropped to its opaque pixels, with the anchor moved to match."""
        box = self.image.getbbox() or (0, 0, 1, 1)
        img = self.image.crop(box)
        return img, (self.anchor[0] - box[0], self.anchor[1] - box[1])


def load_frames_folder(folder):
    """frames/<anim>/<nn>.png + anims.json -> (frames by name, animations)."""
    with open(os.path.join(folder, "anims.json")) as fh:
        spec = json.load(fh)
    frames, anims = {}, {}
    for anim, info in spec.items():
        sub = os.path.join(folder, "frames", anim)
        files = sorted(f for f in os.listdir(sub) if f.lower().endswith(".png"))
        if not files:
            raise SystemExit(f"{anim}: no frames in {sub}")
        durations = info["durations"] if isinstance(info.get("durations"), list) else [info.get("duration", 4)] * len(files)
        if len(durations) != len(files):
            raise SystemExit(f"{anim}: {len(files)} frames but {len(durations)} durations")
        keys = []
        for f, d in zip(files, durations):
            name = f"{anim}_{os.path.splitext(f)[0]}"
            frames[name] = Frame(name, Image.open(os.path.join(sub, f)))
            keys.append([name, int(d)])
        anims[anim] = {"loop": bool(info.get("loop", anim in LOOPING)), "frames": keys}
    return frames, anims


def ms_to_frames(ms):
    return max(1, round(ms * 60 / 1000))


def load_aseprite(json_path, timing=None):
    """An Aseprite json-array export -> (frames by name, animations). Tags become animations."""
    with open(json_path) as fh:
        data = json.load(fh)
    meta = data["meta"]
    sheet = Image.open(os.path.join(os.path.dirname(json_path), meta["image"])).convert("RGBA")
    raw = data["frames"]
    if isinstance(raw, dict):
        raw = list(raw.values())
    anchors = {}
    for sl in meta.get("slices", []):
        if sl["name"].lower() != "anchor":
            continue
        for key in sl["keys"]:
            b, p = key["bounds"], key.get("pivot", {"x": 0, "y": 0})
            anchors[key["frame"]] = (b["x"] + p["x"], b["y"] + p["y"])
    images = []
    current = None
    for i, fr in enumerate(raw):
        r, src, size = fr["frame"], fr["spriteSourceSize"], fr["sourceSize"]
        cell = Image.new("RGBA", (size["w"], size["h"]), (0, 0, 0, 0))
        cell.paste(sheet.crop((r["x"], r["y"], r["x"] + r["w"], r["y"] + r["h"])), (src["x"], src["y"]))
        current = anchors.get(i, current)  # a slice key holds until the next key
        images.append((cell, current, ms_to_frames(fr.get("duration", 100))))
    tags = meta.get("frameTags") or [{"name": "idle", "from": 0, "to": len(images) - 1}]
    frames, anims = {}, {}
    for tag in tags:
        idx = list(range(tag["from"], tag["to"] + 1))
        if tag.get("direction") == "reverse":
            idx.reverse()
        elif tag.get("direction") == "pingpong":
            idx = idx + idx[-2:0:-1]
        keys = []
        for n, i in enumerate(idx):
            name = f"{tag['name']}_{i:02d}"
            if name not in frames:
                frames[name] = Frame(name, images[i][0], images[i][1])
            keys.append([name, images[i][2]])
        over = (timing or {}).get(tag["name"], {})
        if isinstance(over.get("durations"), list):
            if len(over["durations"]) != len(keys):
                raise SystemExit(f"{tag['name']}: {len(keys)} frames but {len(over['durations'])} durations")
            for k, d in zip(keys, over["durations"]):
                k[1] = int(d)
        anims[tag["name"]] = {"loop": bool(over.get("loop", tag["name"] in LOOPING)), "frames": keys}
    return frames, anims


# ------------------------------------------------------------------------------------------------------ packing

def pack(frames, anims):
    """Trims, de-duplicates and shelf-packs frames. Returns (sheet image, sprites.json dict, warnings)."""
    warnings = []
    cells, by_hash, rename = [], {}, {}
    for name in sorted(frames):
        f = frames[name]
        f.find_anchor()
        warnings += f.warnings
        img, anchor = f.trimmed()
        digest = hashlib.sha1(img.tobytes() + repr((img.size, anchor)).encode()).hexdigest()
        if digest in by_hash:
            rename[name] = by_hash[digest]
            continue
        by_hash[digest] = name
        rename[name] = name
        cells.append((name, img, anchor))

    # Tallest first onto shelves, sheet width a power of two.
    cells.sort(key=lambda c: (-c[1].size[1], c[0]))
    total = sum((c[1].size[0] + PADDING) * (c[1].size[1] + PADDING) for c in cells)
    width = 64
    while width < SHEET_MAX_WIDTH and width * width < total * 1.3:
        width *= 2
    width = max(width, max(c[1].size[0] + PADDING for c in cells))
    x = y = shelf = 0
    placed = []
    for name, img, anchor in cells:
        w, h = img.size
        if x + w > width:
            x, y, shelf = 0, y + shelf + PADDING, 0
        placed.append((name, img, anchor, x, y))
        x += w + PADDING
        shelf = max(shelf, h)
    height = 1
    while height < y + shelf:
        height *= 2

    sheet = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    out_frames = []
    for name, img, anchor, px, py in sorted(placed, key=lambda p: p[0]):
        sheet.paste(img, (px, py))
        out_frames.append({"name": name, "x": px, "y": py, "w": img.size[0], "h": img.size[1],
                           "ax": anchor[0], "ay": anchor[1]})
    out_anims = {}
    for anim in sorted(anims):
        a = anims[anim]
        out_anims[anim] = {"loop": a["loop"], "frames": [[rename[n], d] for n, d in a["frames"]]}
    return sheet, {"sheet": "sheet", "width": width, "height": height, "frames": out_frames,
                   "animations": out_anims}, warnings


def write_sprites(char, sheet, sprites):
    dest = out_dir(char)
    os.makedirs(dest, exist_ok=True)
    sheet.save(os.path.join(dest, "sheet.png"))
    with open(os.path.join(dest, "sprites.json"), "w") as fh:
        fh.write(dumps_sprites(sprites))
    return dest


def dumps_sprites(s):
    """Compact but diff-friendly: one line per frame and per animation."""
    lines = ["{", f'  "sheet": "{s["sheet"]}", "width": {s["width"]}, "height": {s["height"]},', '  "frames": [']
    lines += ["    " + json.dumps(f) + ("," if i < len(s["frames"]) - 1 else "") for i, f in enumerate(s["frames"])]
    lines += ["  ],", '  "animations": {']
    names = list(s["animations"])
    lines += [f"    {json.dumps(n)}: {json.dumps(s['animations'][n])}" + ("," if i < len(names) - 1 else "")
              for i, n in enumerate(names)]
    lines += ["  }", "}", ""]
    return "\n".join(lines)


# ------------------------------------------------------------------------------------------------------- checks

def load_moves(char):
    folder = os.path.join(data_dir(char), "moves")
    moves = {}
    if os.path.isdir(folder):
        for f in sorted(os.listdir(folder)):
            if f.endswith(".json"):
                with open(os.path.join(folder, f)) as fh:
                    m = json.load(fh)
                moves[m["id"]] = m
    return moves


def load_palette(char):
    """Art/characters/<id>/palette.json: {"maxColors": n, "colors": ["#rrggbb", ...]}; both optional."""
    path = os.path.join(art_dir(char), "palette.json")
    if not os.path.exists(path):
        return {"maxColors": 32}
    with open(path) as fh:
        return json.load(fh)


def check(char, sheet, sprites, moves=None, palette=None):
    """Returns a list of problems. Empty means the art is ready for the game."""
    moves = load_moves(char) if moves is None else moves
    palette = load_palette(char) if palette is None else palette
    problems = []

    colors = set()
    partial = 0
    raw = sheet.convert("RGBA").tobytes()
    for i in range(0, len(raw), 4):
        r, g, b, a = raw[i], raw[i + 1], raw[i + 2], raw[i + 3]
        if a == 0:
            continue
        if a != 255:
            partial += 1
        colors.add((r, g, b))
    if partial:
        problems.append(f"{partial} semi-transparent pixels: pixel art needs alpha 0 or 255 (turn off anti-aliasing)")
    if MARKER in colors:
        problems.append("anchor magenta (#FF00FF) is still in the sheet")
    limit = palette.get("maxColors", 32)
    if len(colors) > limit:
        problems.append(f"{len(colors)} colours, the limit is {limit}: reduce the palette")
    if palette.get("colors"):
        allowed = {tuple(int(c.lstrip("#")[i:i + 2], 16) for i in (0, 2, 4)) for c in palette["colors"]}
        stray = colors - allowed
        if stray:
            sample = ", ".join("#%02x%02x%02x" % c for c in sorted(stray)[:5])
            problems.append(f"{len(stray)} colours not in palette.json (e.g. {sample})")

    anims = sprites["animations"]
    for name in STATE_ANIMATIONS:
        if name not in anims and name != "idle":
            problems.append(f"missing animation '{name}' (the game shows idle)")
    if "idle" not in anims:
        problems.append("missing animation 'idle', which every other state falls back to")
    for mid, m in moves.items():
        a = anims.get(mid) or (anims.get(m.get("exOf")) if m.get("exOf") else None)
        if a is None:
            problems.append(f"move '{mid}' has no animation")
            continue
        length = sum(d for _, d in a["frames"])
        if a["loop"]:
            problems.append(f"move animation '{mid}' must not loop")
        if length != m["totalFrames"]:
            problems.append(f"move animation '{mid}' lasts {length} frames, the move lasts {m['totalFrames']}")
    return problems


# ------------------------------------------------------------------------------------------------------ preview

def is_crouch_move(move):
    return move.get("input", "").startswith("2") or move["id"].startswith("crouch")


def frame_boxes(move, frame):
    """(hurtboxes, hitboxes) active on a 1-based move frame, as [x, y, w, h] relative to the feet, y up."""
    hurts = [[b["x"], b["y"], b["w"], b["h"]] for b in move.get("hurtboxes", []) if b["frames"][0] <= frame <= b["frames"][1]]
    hits = [[h["box"][k] for k in "xywh"] for h in move.get("hits", []) if h["active"][0] <= frame <= h["active"][1]]
    thr = move.get("throw")
    if thr and "box" in thr and thr.get("active", [0, 0])[0] <= frame <= thr.get("active", [0, 0])[1]:
        hits.append([thr["box"][k] for k in "xywh"])
    return hurts, hits


def preview(char, move_id, scale=3, base_hurt=None):
    """A strip of every distinct frame of a move with boxes drawn over it. Returns the image."""
    out = out_dir(char)
    with open(os.path.join(out, "sprites.json")) as fh:
        sprites = json.load(fh)
    sheet = Image.open(os.path.join(out, "sheet.png")).convert("RGBA")
    moves = load_moves(char)
    move = moves[move_id]
    anim = sprites["animations"].get(move_id) or sprites["animations"][move["exOf"]]
    cells = {f["name"]: f for f in sprites["frames"]}
    if base_hurt is None:
        with open(os.path.join(data_dir(char), "character.json")) as fh:
            c = json.load(fh)["hurtboxes"]
        kind = "air" if move.get("air") else "crouch" if is_crouch_move(move) else "stand"
        base_hurt = [[c[kind][a] for a in "xywh"]]

    # One panel per animation key, showing the boxes of that key's first move frame.
    panels, t = [], 1
    for name, dur in anim["frames"]:
        panels.append((name, t, dur))
        t += dur
    cw, ch, foot = 140, 130, (40, 118)
    strip = Image.new("RGBA", (cw * len(panels) * scale, ch * scale), (40, 44, 52, 255))
    for i, (name, start, dur) in enumerate(panels):
        panel = Image.new("RGBA", (cw, ch), (40, 44, 52, 255))
        f = cells[name]
        cell = sheet.crop((f["x"], f["y"], f["x"] + f["w"], f["y"] + f["h"]))
        panel.alpha_composite(cell, (foot[0] - f["ax"], foot[1] - f["ay"]))
        overlay = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
        d = ImageDraw.Draw(overlay)
        hurts, hits = frame_boxes(move, start)
        for color, boxes in (((60, 130, 255), base_hurt + hurts), ((255, 40, 40), hits)):
            for x, y, w, h in boxes:
                r = (foot[0] + x, foot[1] - y - h, foot[0] + x + w - 1, foot[1] - y - 1)
                d.rectangle(r, fill=color + (70,), outline=color + (255,))
        d.line((0, foot[1], cw, foot[1]), fill=(255, 255, 255, 60))
        d.rectangle((foot[0] - 1, foot[1] - 1, foot[0] + 1, foot[1] + 1), fill=(255, 220, 0, 255))
        d.text((3, 2), f"f{start}-{start + dur - 1}", fill=(255, 255, 255, 230))
        panel.alpha_composite(overlay)
        strip.paste(panel.resize((cw * scale, ch * scale), Image.NEAREST), (i * cw * scale, 0))
    return strip


# ------------------------------------------------------------------------------------------------------ stand-in

# Mannequin palette: outline, skin, skin shade, cloth, cloth shade (back limbs use the shade colours).
STANDIN_COLORS = [(24, 20, 28), (236, 188, 140), (190, 136, 96), (200, 48, 40), (130, 28, 32), (60, 80, 150),
                  (36, 48, 100), (250, 230, 120)]
BASE_POSE = {
    "hip": (0, 42), "neck": (2, 68), "head": (4, 77),
    "f_elbow": (12, 56), "f_hand": (18, 64), "b_elbow": (-4, 54), "b_hand": (8, 60),
    "f_knee": (8, 22), "f_foot": (12, 0), "b_knee": (-6, 22), "b_foot": (-12, 0),
}


def pose(**changes):
    p = dict(BASE_POSE)
    shift = changes.pop("shift", (0, 0))
    upper = changes.pop("upper", (0, 0))  # moves hip-up joints together
    for k in ("hip", "neck", "head", "f_elbow", "f_hand", "b_elbow", "b_hand"):
        p[k] = (p[k][0] + upper[0], p[k][1] + upper[1])
    p.update(changes)
    return {k: (x + shift[0], y + shift[1]) for k, (x, y) in p.items()}


def rotate(p, degrees, around=(0, 0)):
    a = math.radians(degrees)
    out = {}
    for k, (x, y) in p.items():
        dx, dy = x - around[0], y - around[1]
        out[k] = (around[0] + dx * math.cos(a) - dy * math.sin(a), around[1] + dx * math.sin(a) + dy * math.cos(a))
    return out


def lerp_pose(a, b, t):
    return {k: (a[k][0] + (b[k][0] - a[k][0]) * t, a[k][1] + (b[k][1] - a[k][1]) * t) for k in a}


def draw_mannequin(p, size=(110, 120), anchor=(45, 112), tint=None):
    """Draws a pose (joints in pixels from the feet, y up) with a magenta anchor pixel at the feet."""
    img = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    ol, skin, skin_d, cloth, cloth_d, pants, pants_d, belt = STANDIN_COLORS
    if tint:
        skin, cloth, pants = tint, tint, tint

    def pt(k):
        x, y = p[k]
        return (anchor[0] + round(x), anchor[1] - round(y))

    def limb(a, b, c, color, width):
        d.line([pt(a), pt(b), pt(c)], fill=ol, width=width + 2, joint="curve")
        d.line([pt(a), pt(b), pt(c)], fill=color, width=width, joint="curve")

    limb("neck", "b_elbow", "b_hand", skin_d, 5)
    limb("hip", "b_knee", "b_foot", pants_d, 7)
    d.line([pt("hip"), pt("neck")], fill=ol, width=15)
    d.line([pt("hip"), pt("neck")], fill=cloth, width=13)
    hx, hy = pt("hip")
    d.rectangle((hx - 7, hy - 1, hx + 7, hy + 2), fill=belt, outline=ol)
    limb("hip", "f_knee", "f_foot", pants, 7)
    hx, hy = pt("head")
    d.ellipse((hx - 8, hy - 8, hx + 8, hy + 8), fill=skin, outline=ol)
    limb("neck", "f_elbow", "f_hand", skin, 5)
    img.putpixel(anchor, MARKER + (255,))
    return img


def standin_poses(move):
    """Startup, active and recovery poses for a move, aimed at its first hitbox."""
    hits = move.get("hits") or []
    air = move.get("air", False)
    crouch = is_crouch_move(move)
    base = pose(upper=(0, -14), f_knee=(14, 14), b_knee=(-12, 12), b_foot=(-16, 0)) if crouch else pose()
    if air:
        base = pose(f_knee=(14, 28), f_foot=(6, 14), b_knee=(2, 26), b_foot=(-8, 16))
    if move.get("projectile"):
        pr = move["projectile"]
        target, limb = (pr["x"], pr["y"]), "hand"
    elif move.get("throw"):
        b = move["throw"].get("box", {"x": 10, "y": 40, "w": 20, "h": 20})
        target, limb = (b["x"] + b["w"] // 2, b["y"] + b["h"] // 2), "hand"
    elif hits:
        b = hits[0]["box"]
        target = (b["x"] + b["w"] * 3 // 4, b["y"] + b["h"] // 2)
        limb = "foot" if target[1] < 34 or "kick" in move["id"] else "hand"
    else:
        target, limb = (24, 60), "hand"
    if limb == "hand":
        hip, neck = base["hip"], base["neck"]
        reach = (neck[0] + (target[0] - neck[0]) * 0.5, neck[1] + (target[1] - neck[1]) * 0.5 + 3)
        active = dict(base, f_hand=target, f_elbow=reach, neck=(neck[0] + 4, neck[1]), head=(base["head"][0] + 5, base["head"][1]))
        windup = dict(base, f_hand=(base["f_hand"][0] - 10, base["f_hand"][1]), f_elbow=(base["f_elbow"][0] - 10, base["f_elbow"][1] - 2))
    else:
        hip = base["hip"]
        knee = (hip[0] + (target[0] - hip[0]) * 0.45, hip[1] + (target[1] - hip[1]) * 0.45 + 6)
        active = dict(base, f_foot=target, f_knee=knee, neck=(base["neck"][0] - 6, base["neck"][1]), head=(base["head"][0] - 7, base["head"][1] - 1))
        windup = dict(base, f_knee=(base["f_knee"][0] + 4, base["f_knee"][1] + 14), f_foot=(base["f_foot"][0] + 2, base["f_foot"][1] + 12))
    return windup, active, base


def standin_move_keys(move):
    """(pose, duration) keys covering exactly the move's frames: startup, active, recovery."""
    total = move["totalFrames"]
    hits = move.get("hits") or []
    if hits:
        start, end = hits[0]["active"][0], hits[-1]["active"][1]
    elif move.get("projectile"):
        start = move["projectile"]["spawnFrame"]
        end = min(total, start + 3)
    elif move.get("throw"):
        a = move["throw"].get("active", [3, 4])
        start, end = a[0], a[1]
    else:
        start, end = max(1, total // 3), max(1, total // 3) + 2
    windup, active, base = standin_poses(move)
    keys = []
    startup = start - 1
    if startup >= 2:
        keys += [(lerp_pose(base, windup, 0.6), startup - startup // 2), (windup, startup // 2)]
    elif startup == 1:
        keys.append((windup, 1))
    keys.append((active, end - start + 1))
    rec = total - end
    if rec >= 2:
        keys += [(lerp_pose(active, base, 0.5), rec - rec // 2), (base, rec // 2)]
    elif rec == 1:
        keys.append((base, 1))
    return keys


def standin_state_keys():
    """Loops and reactions for the non-move states."""
    walk = lambda s: pose(f_knee=(8 + s * 6, 22), f_foot=(12 + s * 10, 0 if s <= 0 else 3), b_knee=(-6 - s * 6, 22), b_foot=(-12 - s * 10, 0 if s >= 0 else 3))
    crouch = pose(upper=(0, -14), f_knee=(14, 14), b_knee=(-12, 12), b_foot=(-16, 0))
    air = pose(f_knee=(14, 28), f_foot=(6, 14), b_knee=(2, 26), b_foot=(-8, 16))
    hit = pose(upper=(-6, -2), neck=(-8, 64), head=(-11, 72), f_hand=(4, 50), f_elbow=(2, 56))
    block = pose(f_hand=(12, 72), f_elbow=(10, 60), b_hand=(14, 66), b_elbow=(4, 58))
    cblock = pose(upper=(0, -14), f_knee=(14, 14), b_knee=(-12, 12), b_foot=(-16, 0), f_hand=(12, 58), f_elbow=(10, 46), b_hand=(14, 52), b_elbow=(4, 44))
    chit = pose(upper=(-6, -16), f_knee=(14, 14), b_knee=(-12, 12), b_foot=(-16, 0), neck=(-8, 50), head=(-11, 58))
    down = rotate(pose(), 80, (0, 0))
    down = {k: (x - 30, max(y, 2)) for k, (x, y) in down.items()}
    return {
        "idle": [(pose(), 10), (pose(upper=(0, -1)), 10), (pose(upper=(0, -2)), 10), (pose(upper=(0, -1)), 10)],
        "walk_forward": [(walk(s), 6) for s in (1, 0, -1, 0)],
        "walk_back": [(walk(s), 6) for s in (-1, 0, 1, 0)],
        "crouch": [(crouch, 30)],
        "jump_start": [(pose(upper=(0, -6), f_knee=(12, 18), b_knee=(-10, 18)), 4)],
        "air": [(air, 8), (pose(f_knee=(12, 30), f_foot=(4, 18), b_knee=(0, 28), b_foot=(-10, 20)), 8)],
        "landing": [(pose(upper=(0, -8), f_knee=(14, 16), b_knee=(-12, 16)), 3)],
        "dash_forward": [(pose(upper=(6, -4), f_knee=(18, 22), f_foot=(26, 4)), 10), (pose(), 10)],
        "dash_back": [(pose(upper=(-6, -2), b_knee=(-14, 22), b_foot=(-24, 4)), 12), (pose(), 12)],
        "hitstun": [(hit, 30)],
        "crouch_hitstun": [(chit, 30)],
        "blockstun": [(block, 30)],
        "crouch_blockstun": [(cblock, 30)],
        "air_hit": [(rotate(hit, 25, (0, 40)), 30)],
        "knockdown": [(down, 60)],
        "thrown": [(rotate(hit, 15, (0, 40)), 30)],
    }


def make_standin(char):
    """Writes frames/<anim>/<nn>.png and anims.json under Art/characters/<char>/."""
    base = art_dir(char)
    spec = {}
    groups = dict(standin_state_keys())
    for mid, m in load_moves(char).items():
        groups[mid] = standin_move_keys(m)
    for anim, keys in groups.items():
        sub = os.path.join(base, "frames", anim)
        os.makedirs(sub, exist_ok=True)
        for f in os.listdir(sub):
            if f.endswith(".png"):
                os.remove(os.path.join(sub, f))
        tint = (250, 230, 120) if anim == "super" else None
        for i, (p, _) in enumerate(keys):
            draw_mannequin(p, tint=tint).save(os.path.join(sub, f"{i:02d}.png"))
        spec[anim] = {"loop": anim in LOOPING, "durations": [d for _, d in keys]}
    with open(os.path.join(base, "anims.json"), "w") as fh:
        fh.write("{\n" + ",\n".join(f"  {json.dumps(k)}: {json.dumps(v)}" for k, v in sorted(spec.items())) + "\n}\n")
    with open(os.path.join(base, "palette.json"), "w") as fh:
        json.dump({"maxColors": 32, "colors": ["#%02x%02x%02x" % c for c in STANDIN_COLORS]}, fh, indent=2)
        fh.write("\n")
    return base


# -------------------------------------------------------------------------------------------------------- stages

SCREEN_W, SCREEN_H, FLOOR_ROW = 384, 216, 216 - 24
STAGE_HALF = 288


def stage_art_dir(stage):
    return os.path.join(ROOT, "Art", "stages", stage)


def stage_out_dir(stage):
    return os.path.join(ROOT, "Game", "Assets", "Resources", "Art", "stages", stage)


def needed_width(parallax):
    """Layer width that covers the camera's whole travel at this parallax (in hundredths)."""
    travel = STAGE_HALF - SCREEN_W // 2
    return SCREEN_W + 2 * travel * parallax // 100


def build_stage(stage):
    """Art/stages/<id>/stage.json + layer PNGs -> Resources/Art/stages/<id>/. Returns (dest, spec, problems)."""
    src = stage_art_dir(stage)
    with open(os.path.join(src, "stage.json")) as fh:
        spec = json.load(fh)
    dest = stage_out_dir(stage)
    os.makedirs(dest, exist_ok=True)
    out = {"id": spec.get("id", stage), "name": spec.get("name", stage), "layers": []}
    problems = []
    for layer in spec["layers"]:
        img = Image.open(os.path.join(src, layer["image"])).convert("RGBA")
        frames = int(layer.get("frames", 1))
        if img.size[0] % frames:
            problems.append(f"{layer['image']}: width {img.size[0]} does not split into {frames} frames")
        w, h = img.size[0] // frames, img.size[1]
        par = int(layer["parallax"])
        if w < needed_width(par):
            problems.append(f"{layer['image']}: {w} px wide, parallax {par} needs at least {needed_width(par)}")
        raw = img.tobytes()
        if any(raw[i] not in (0, 255) for i in range(3, len(raw), 4)):
            problems.append(f"{layer['image']}: semi-transparent pixels (alpha must be 0 or 255)")
        name = os.path.splitext(layer["image"])[0]
        img.save(os.path.join(dest, name + ".png"))
        entry = {"image": name, "w": w, "h": h, "parallax": par, "top": int(layer.get("top", 0))}
        if frames > 1:
            entry.update(frames=frames, frameDuration=int(layer.get("frameDuration", 8)))
        if layer.get("foreground"):
            entry["foreground"] = True
        out["layers"].append(entry)
    with open(os.path.join(dest, "stage.json"), "w") as fh:
        fh.write("{\n" + f'  "id": {json.dumps(out["id"])}, "name": {json.dumps(out["name"])},\n  "layers": [\n')
        fh.write(",\n".join("    " + json.dumps(l) for l in out["layers"]) + "\n  ]\n}\n")
    return dest, out, problems


def make_standin_stage(stage="marineford"):
    """Placeholder Marineford layers: sky, bay with moving water, fortress, plaza wall, plaza floor, foreground."""
    src = stage_art_dir(stage)
    os.makedirs(src, exist_ok=True)
    layers = []

    def save(name, img, parallax, top, **kw):
        img.save(os.path.join(src, name + ".png"))
        layers.append({"image": name + ".png", "parallax": parallax, "top": top, **kw})

    # Sky: hard colour bands and a few blocky clouds.
    sky = Image.new("RGBA", (SCREEN_W, 150), (0, 0, 0, 255))
    d = ImageDraw.Draw(sky)
    for i, c in enumerate([(92, 148, 214), (112, 166, 224), (136, 184, 232), (164, 204, 238), (190, 220, 242)]):
        d.rectangle((0, i * 30, SCREEN_W, i * 30 + 29), fill=c + (255,))
    for cx, cy, cw in [(40, 22, 46), (150, 40, 30), (260, 16, 58), (330, 52, 26)]:
        d.rectangle((cx, cy, cx + cw, cy + 7), fill=(244, 248, 252, 255))
        d.rectangle((cx + 8, cy - 5, cx + cw - 10, cy), fill=(244, 248, 252, 255))
    save("sky", sky, 0, 0)

    # Bay: sea with 4 frames of moving wave lines and distant ship silhouettes.
    bw = needed_width(15) + 8
    bay = Image.new("RGBA", (bw * 4, 40), (0, 0, 0, 0))
    for f in range(4):
        d = ImageDraw.Draw(bay)
        x0 = f * bw
        d.rectangle((x0, 10, x0 + bw - 1, 39), fill=(40, 92, 150, 255))
        for row in range(14, 40, 6):
            for x in range(0, bw, 16):
                xx = x0 + (x + f * 4 + row * 3) % bw
                d.line((xx, row, min(xx + 6, x0 + bw - 1), row), fill=(96, 150, 200, 255))
        for sx in (60, 210, 330):
            d.polygon([(x0 + sx, 10), (x0 + sx + 30, 10), (x0 + sx + 26, 14), (x0 + sx + 4, 14)], fill=(52, 60, 76, 255))
            d.rectangle((x0 + sx + 13, 0, x0 + sx + 15, 9), fill=(52, 60, 76, 255))
            d.rectangle((x0 + sx + 6, 2, x0 + sx + 12, 8), fill=(220, 224, 230, 255))
    save("bay", bay, 15, 104, frames=4, frameDuration=12)

    # Fortress: a pale stone wall with towers and window slits, the headquarters behind the plaza.
    fw = needed_width(35) + 8
    fort = Image.new("RGBA", (fw, 120), (0, 0, 0, 0))
    d = ImageDraw.Draw(fort)
    stone, shade, dark = (212, 208, 196, 255), (170, 166, 156, 255), (70, 74, 84, 255)
    d.rectangle((0, 60, fw, 119), fill=shade)
    mid = fw // 2
    d.rectangle((mid - 70, 10, mid + 70, 119), fill=stone)
    d.polygon([(mid - 78, 12), (mid, -2), (mid + 78, 12)], fill=(60, 96, 150, 255))
    for tx in (mid - 150, mid + 120, 30, fw - 60):
        d.rectangle((tx, 30, tx + 30, 119), fill=stone)
        d.rectangle((tx - 2, 26, tx + 32, 32), fill=shade)
    for y in range(24, 110, 16):
        for x in range(mid - 60, mid + 60, 14):
            d.rectangle((x, y, x + 3, y + 7), fill=dark)
    for x in range(0, fw, 10):
        d.rectangle((x, 56, x + 5, 60), fill=stone)
    save("fortress", fort, 35, 62)

    # Plaza wall: a low wall with railings and crates just behind the fighters.
    pw = needed_width(70) + 8
    wall = Image.new("RGBA", (pw, 40), (0, 0, 0, 0))
    d = ImageDraw.Draw(wall)
    d.rectangle((0, 16, pw, 39), fill=(150, 132, 110, 255))
    d.rectangle((0, 16, pw, 18), fill=(186, 168, 140, 255))
    for x in range(0, pw, 24):
        d.line((x, 18, x, 39), fill=(118, 102, 86, 255))
    for x in range(0, pw, 12):
        d.rectangle((x, 4, x + 1, 15), fill=(60, 60, 70, 255))
    d.rectangle((0, 2, pw, 4), fill=(60, 60, 70, 255))
    for cx in (40, 200, 360, pw - 70):
        d.rectangle((cx, 20, cx + 22, 39), fill=(140, 98, 58, 255), outline=(84, 58, 36, 255))
        d.line((cx, 20, cx + 22, 39), fill=(84, 58, 36, 255))
    save("plaza_wall", wall, 70, FLOOR_ROW - 40 + 2)

    # Plaza floor: moves with the fighters, flagstones from the floor line down.
    flw = needed_width(100)
    floor = Image.new("RGBA", (flw, 216 - FLOOR_ROW + 4), (0, 0, 0, 0))
    d = ImageDraw.Draw(floor)
    d.rectangle((0, 0, flw, floor.size[1]), fill=(176, 160, 132, 255))
    d.rectangle((0, 0, flw, 3), fill=(140, 126, 104, 255))
    for row, y in enumerate(range(4, floor.size[1], 8)):
        d.line((0, y, flw, y), fill=(140, 126, 104, 255))
        for x in range(row * 12 % 24, flw, 24):
            d.line((x, y, x, y + 8), fill=(140, 126, 104, 255))
    save("plaza_floor", floor, 100, FLOOR_ROW - 4)

    # Foreground: bollards and chain at the bottom edge, passing faster than the floor.
    gw = needed_width(130) + 8
    fg = Image.new("RGBA", (gw, 14), (0, 0, 0, 0))
    d = ImageDraw.Draw(fg)
    for x in range(10, gw, 90):
        d.rectangle((x, 2, x + 7, 13), fill=(48, 52, 60, 255))
        d.rectangle((x - 1, 1, x + 8, 3), fill=(80, 86, 96, 255))
        if x + 90 < gw:
            for t in range(0, 82, 4):
                sag = int(4 * math.sin(math.pi * t / 82))
                d.rectangle((x + 8 + t, 5 + sag, x + 9 + t, 6 + sag), fill=(48, 52, 60, 255))
    save("foreground", fg, 130, 216 - 14, foreground=True)

    with open(os.path.join(src, "stage.json"), "w") as fh:
        json.dump({"id": stage, "name": "Marineford", "layers": layers}, fh, indent=2)
        fh.write("\n")
    return src


# ----------------------------------------------------------------------------------------------------------- CLI

def build(char, aseprite=None):
    src = art_dir(char)
    if aseprite:
        timing = None
        tpath = os.path.join(src, "anims.json")
        if os.path.exists(tpath):
            with open(tpath) as fh:
                timing = json.load(fh)
        frames, anims = load_aseprite(aseprite, timing)
    else:
        frames, anims = load_frames_folder(src)
    sheet, sprites, warnings = pack(frames, anims)
    dest = write_sprites(char, sheet, sprites)
    return dest, sheet, sprites, warnings


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    b = sub.add_parser("build", help="pack frames into the game's sheet.png + sprites.json")
    b.add_argument("character")
    b.add_argument("--aseprite", help="Aseprite JSON export to read instead of frames/")
    c = sub.add_parser("check", help="check built sprites")
    c.add_argument("character")
    p = sub.add_parser("preview", help="draw a move's frames with its boxes")
    p.add_argument("character")
    p.add_argument("move", nargs="+", help="move ids, or 'all'")
    p.add_argument("--out", help="output folder (default: build/previews)")
    s = sub.add_parser("standin", help="draw stand-in mannequin frames")
    s.add_argument("character")
    st = sub.add_parser("stage", help="build a stage's layers into the game (with --standin, draw placeholder layers first)")
    st.add_argument("stage")
    st.add_argument("--standin", action="store_true")
    args = ap.parse_args(argv)

    if args.cmd == "stage":
        if args.standin:
            print("wrote", make_standin_stage(args.stage))
        dest, spec, problems = build_stage(args.stage)
        print(f"wrote {dest} ({len(spec['layers'])} layers)")
        for pr in problems:
            print("problem:", pr)
        print("ok" if not problems else f"{len(problems)} problem(s)")
        return 1 if problems else 0

    if args.cmd == "standin":
        print("wrote", make_standin(args.character))
        args.cmd = "build"
        args.aseprite = None
    if args.cmd == "build":
        dest, sheet, sprites, warnings = build(args.character, args.aseprite)
        for w in warnings:
            print("warning:", w)
        print(f"wrote {dest} ({sheet.size[0]}x{sheet.size[1]}, {len(sprites['frames'])} cells, "
              f"{len(sprites['animations'])} animations)")
        problems = check(args.character, sheet, sprites)
    elif args.cmd == "check":
        dest = out_dir(args.character)
        with open(os.path.join(dest, "sprites.json")) as fh:
            sprites = json.load(fh)
        problems = check(args.character, Image.open(os.path.join(dest, "sheet.png")).convert("RGBA"), sprites)
    else:
        out = args.out or os.path.join(ROOT, "build", "previews")
        os.makedirs(out, exist_ok=True)
        ids = list(load_moves(args.character)) if args.move == ["all"] else args.move
        for mid in ids:
            path = os.path.join(out, f"{args.character}_{mid}.png")
            preview(args.character, mid).save(path)
            print("wrote", path)
        return 0
    for pr in problems:
        print("problem:", pr)
    print("ok" if not problems else f"{len(problems)} problem(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
