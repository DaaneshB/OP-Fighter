"""Tests for the art pipeline. Run: python -m pytest tools/art/tests"""
import json
import os
import sys

from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
import opf_art  # noqa: E402

RED, MAGENTA = (200, 40, 40, 255), (255, 0, 255, 255)


def figure(w=20, h=30, anchor=(8, 29), fill=RED):
    img = Image.new("RGBA", (40, 40), (0, 0, 0, 0))
    for x in range(4, 4 + w // 2):
        for y in range(5, 5 + h - 5):
            img.putpixel((x, y), fill)
    if anchor:
        img.putpixel(anchor, MAGENTA)
    return img


def test_marker_pixel_sets_anchor_and_is_erased():
    f = opf_art.Frame("a", figure())
    f.find_anchor()
    assert f.anchor == (8, 29)
    assert f.image.getpixel((8, 29))[3] == 0
    assert not f.warnings


def test_missing_marker_uses_bottom_centre_and_warns():
    f = opf_art.Frame("a", figure(anchor=None))
    f.find_anchor()
    assert f.anchor == (9, 29)
    assert f.warnings


def test_pack_trims_dedupes_and_keeps_anchor():
    frames = {"idle_00": opf_art.Frame("idle_00", figure()), "idle_01": opf_art.Frame("idle_01", figure()),
              "walk_00": opf_art.Frame("walk_00", figure(fill=(10, 10, 200, 255)))}
    anims = {"idle": {"loop": True, "frames": [["idle_00", 4], ["idle_01", 4]]},
             "walk": {"loop": True, "frames": [["walk_00", 6]]}}
    sheet, sprites, _ = opf_art.pack(frames, anims)
    names = [f["name"] for f in sprites["frames"]]
    assert names == ["idle_00", "walk_00"]  # idle_01 is identical to idle_00
    assert sprites["animations"]["idle"]["frames"] == [["idle_00", 4], ["idle_00", 4]]
    cell = sprites["frames"][0]
    # Trimmed to the opaque block (x 4..13, y 5..29, plus the anchor pixel's column/row inside it).
    assert (cell["w"], cell["h"]) == (10, 25)
    assert (cell["ax"], cell["ay"]) == (4, 24)
    assert sheet.size[0] & (sheet.size[0] - 1) == 0 and sheet.size[1] & (sheet.size[1] - 1) == 0


def test_check_flags_semi_transparency_colours_and_timing():
    img = Image.new("RGBA", (8, 8), (0, 0, 0, 0))
    img.putpixel((0, 0), (10, 10, 10, 128))
    for i in range(1, 6):
        img.putpixel((i, 1), (i * 40, 0, 0, 255))
    sprites = {"animations": {"idle": {"loop": True, "frames": [["a", 4]]},
                              "jab": {"loop": False, "frames": [["a", 5]]}}}
    moves = {"jab": {"id": "jab", "totalFrames": 12}}
    problems = opf_art.check("x", img, sprites, moves=moves, palette={"maxColors": 3})
    text = "\n".join(problems)
    assert "semi-transparent" in text
    assert "colours, the limit is 3" in text
    assert "'jab' lasts 5 frames, the move lasts 12" in text


def test_aseprite_export_reads_tags_slices_and_durations(tmp_path):
    sheet = Image.new("RGBA", (80, 40), (0, 0, 0, 0))
    sheet.paste(figure(anchor=None), (0, 0))
    sheet.paste(figure(anchor=None, fill=(10, 10, 200, 255)), (40, 0))
    sheet.save(tmp_path / "luffy.png")
    data = {
        "frames": [
            {"filename": "0", "frame": {"x": 0, "y": 0, "w": 40, "h": 40}, "spriteSourceSize": {"x": 0, "y": 0, "w": 40, "h": 40},
             "sourceSize": {"w": 40, "h": 40}, "duration": 100},
            {"filename": "1", "frame": {"x": 40, "y": 0, "w": 40, "h": 40}, "spriteSourceSize": {"x": 0, "y": 0, "w": 40, "h": 40},
             "sourceSize": {"w": 40, "h": 40}, "duration": 50},
        ],
        "meta": {"image": "luffy.png",
                 "frameTags": [{"name": "idle", "from": 0, "to": 1, "direction": "forward"}],
                 "slices": [{"name": "anchor", "keys": [{"frame": 0, "bounds": {"x": 6, "y": 28, "w": 4, "h": 2},
                                                          "pivot": {"x": 2, "y": 1}}]}]},
    }
    (tmp_path / "luffy.json").write_text(json.dumps(data))
    frames, anims = opf_art.load_aseprite(str(tmp_path / "luffy.json"))
    assert anims["idle"]["loop"] is True
    assert [d for _, d in anims["idle"]["frames"]] == [6, 3]  # 100 ms and 50 ms at 60 fps
    assert frames["idle_00"].anchor == (8, 29)
    assert frames["idle_01"].anchor == (8, 29)  # a slice key holds for later frames


def test_standin_move_keys_cover_the_move_with_active_frames_on_their_own_key():
    move = {"id": "stand_heavy", "input": "5H", "totalFrames": 32,
            "hits": [{"active": [9, 12], "box": {"x": 18, "y": 40, "w": 52, "h": 22}}]}
    keys = opf_art.standin_move_keys(move)
    durations = [d for _, d in keys]
    assert sum(durations) == 32
    starts = [1 + sum(durations[:i]) for i in range(len(durations))]
    assert 9 in starts and durations[starts.index(9)] == 4


def test_shipped_placeholder_passes_check():
    out = opf_art.out_dir("placeholder")
    with open(os.path.join(out, "sprites.json")) as fh:
        sprites = json.load(fh)
    sheet = Image.open(os.path.join(out, "sheet.png")).convert("RGBA")
    assert opf_art.check("placeholder", sheet, sprites) == []


def test_needed_width_covers_camera_travel():
    assert opf_art.needed_width(0) == 384
    assert opf_art.needed_width(100) == 576  # the floor spans the whole stage


def test_stage_build_flags_narrow_layers(tmp_path, monkeypatch):
    src, out = tmp_path / "src", tmp_path / "out"
    src.mkdir()
    Image.new("RGBA", (400, 20), (90, 90, 90, 255)).save(src / "floor.png")
    Image.new("RGBA", (420 * 2, 20), (90, 90, 200, 255)).save(src / "sea.png")
    (src / "stage.json").write_text(json.dumps({"id": "t", "layers": [
        {"image": "floor.png", "parallax": 100, "top": 190},
        {"image": "sea.png", "parallax": 15, "top": 100, "frames": 2, "frameDuration": 10}]}))
    monkeypatch.setattr(opf_art, "stage_art_dir", lambda s: str(src))
    monkeypatch.setattr(opf_art, "stage_out_dir", lambda s: str(out))
    dest, spec, problems = opf_art.build_stage("t")
    assert len(problems) == 1 and "floor.png" in problems[0] and "576" in problems[0]
    sea = spec["layers"][1]
    assert (sea["w"], sea["frames"], sea["frameDuration"]) == (420, 2, 10)
    assert json.loads((out / "stage.json").read_text())["layers"][0]["image"] == "floor"
