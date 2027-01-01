#!/usr/bin/env python3
"""Export Wanderhold water tileset v2 review assets. Does not commit or push."""
import json
import math
from pathlib import Path
import numpy as np
from PIL import Image

from water_v2 import (
    OUT, CELL, LEVELS, BLUR, paint_base, grass_canvas, geodesic_to_lake,
    W1, W2, W3, C,
)

DECOR = Path("/workspace/parynochia-art/water/pond_kit_v2/decor")
FRAMES = 6
DIRS = 8

def gblur(a, sigma):
    r = max(1, int(sigma * 3))
    x = np.arange(-r, r + 1)
    k = np.exp(-(x * x) / (2 * sigma * sigma))
    k /= k.sum()
    p = np.pad(a, ((0, 0), (r, r)), mode="edge")
    tmp = np.stack([np.convolve(row, k, mode="valid") for row in p])
    p = np.pad(tmp, ((r, r), (0, 0)), mode="edge")
    return np.stack([np.convolve(col, k, mode="valid") for col in p.T], axis=1)

def flow_field(wp, sd):
    """Per-pixel flow direction, snapped to 8 compass directions.

    Along-channel direction is perpendicular to the gradient of distance-to-shore,
    so it follows the banks. The sign is chosen toward the lake (decreasing
    geodesic distance through water), i.e. rivers are assumed to drain into the lake.
    Returns idx 0..7 (0 east, 1 north-east, ... counter-clockwise on screen), weight 0..1.
    """
    lake = wp & (sd > 34)
    geo = geodesic_to_lake(wp, lake)
    filled = geo.copy()
    filled[filled > 1e5] = 0
    bl = gblur(filled.astype(float), 10)
    gy, gx = np.gradient(bl)
    down_x = -gx
    down_y = -gy
    sy, sx = np.gradient(gblur(sd.astype(float), 4))
    tx = -sy
    ty = sx
    dot = tx * down_x + ty * down_y
    tx = np.where(dot < 0, -tx, tx)
    ty = np.where(dot < 0, -ty, ty)
    mag = np.hypot(tx, ty) + 1e-6
    tx = tx / mag
    ty = ty / mag
    wt = wp.astype(float)
    den = np.maximum(gblur(wt, 8), 1e-3)
    bx = gblur(tx * wt, 8) / den
    by = gblur(ty * wt, 8) / den
    ang = np.arctan2(-by, bx)
    idx = np.mod(np.round(ang / (math.pi / 4)).astype(int), 8)
    # rivers flow; lake interior stays still; mouth fades as the channel widens
    narrow = np.clip((32.0 - sd) / 10.0, 0, 1)
    weight = np.where(wp, narrow, 0.0)
    weight = np.where(lake, 0.0, weight)
    weight[~wp] = 0
    return idx, weight, lake, geo

def streaks(angle, frame, xx, yy, frames=FRAMES):
    ca = math.cos(angle)
    sa = math.sin(angle)
    along = xx * ca - yy * sa
    across = xx * sa + yy * ca
    shift = frame * (22.0 / frames)
    lane = np.floor(across / 10.0)
    u = along - shift + (lane % 2) * 8.0
    pu = np.mod(u, 22.0)
    pv = np.mod(across, 10.0)
    return (pu < 14.0) & (pv < 1.8)

def compose(water, frame=0, animate=True):
    shore, deep, wp, deepm, q, f, sd = paint_base(water)
    H, W = wp.shape
    idx, weight, lake, geo = flow_field(wp, sd)
    base = np.array(grass_canvas(W, H)).copy()
    sm = shore[:, :, 3] > 0
    base[sm] = shore[sm]
    dm = deep[:, :, 3] > 0
    base[dm] = deep[dm]
    yy, xx = np.mgrid[0:H, 0:W]
    if animate:
        for d in range(DIRS):
            sel = wp & (idx == d) & (weight > 0.18)
            dash = streaks(d * math.pi / 4, frame, xx, yy)
            base[sel & dash] = W3
        # still shimmer on lake and slow water
        still = wp & (weight <= 0.18)
        ph = frame % 4
        # short horizontal glints, not diagonal rain streaks
        cellx = np.mod(xx + ph * 2, 28)
        celly = np.mod(yy + (ph % 2), 18)
        spark = still & (celly == 0) & (cellx < 4) & (np.mod(xx // 28 + yy // 18, 2) == 0)
        base[spark] = W3
        cellx2 = np.mod(xx + 11 + ph, 34)
        celly2 = np.mod(yy + 7, 22)
        spark2 = still & (celly2 == 0) & (cellx2 < 3) & (np.mod(xx // 34 + yy // 22, 4) == 1)
        base[spark2] = W3
    return base, shore, deep, wp, deepm, idx, weight, q

def paste(dst, src, xy):
    dst.alpha_composite(src, xy)

def peasant():
    im = Image.open("/workspace/parynochia-art/characters/pixellab_peasant_v2/idle/idle_s.png").convert("RGBA")
    return im.crop((63, 45, 126, 176))

def scaled(path, factor):
    im = Image.open(path).convert("RGBA")
    w = max(1, int(round(im.width * factor)))
    h = max(1, int(round(im.height * factor)))
    return im.resize((w, h), Image.Resampling.NEAREST)

def decorate(img, frame=0):
    im = Image.fromarray(img).convert("RGBA")
    reeds_a = Image.open(DECOR / "reeds_a" / f"frame_{frame % 4:03d}.png").convert("RGBA")
    reeds_b = Image.open(DECOR / "reeds_b" / f"frame_{frame % 4:03d}.png").convert("RGBA")
    catt = Image.open(DECOR / "cattails" / f"frame_{frame % 4:03d}.png").convert("RGBA")
    # reeds along banks, positions chosen on the v1 map
    # bottom of each reed sprite sits on the muddy bank
    spots = [
        (reeds_a, (962, 4)),
        (catt, (1048, 58)),
        (reeds_b, (980, 128)),
        (reeds_a, (1052, 150)),
        (catt, (1196, 184)),
        (reeds_b, (926, 200)),
        (reeds_a, (1106, 254)),
        (catt, (1160, 290)),
        (reeds_b, (890, 272)),
        (reeds_a, (386, 308)),
        (catt, (512, 326)),
        (reeds_b, (278, 344)),
        (reeds_a, (800, 344)),
        (catt, (242, 380)),
        (reeds_b, (890, 398)),
        (reeds_a, (206, 416)),
        (catt, (818, 434)),
        (reeds_b, (746, 452)),
        (reeds_a, (170, 488)),
        (catt, (674, 488)),
        (reeds_b, (152, 578)),
        (reeds_a, (656, 596)),
        (catt, (170, 632)),
        (reeds_b, (602, 630)),
        (reeds_a, (224, 686)),
        (catt, (530, 686)),
        (reeds_b, (350, 704)),
        (reeds_a, (458, 704)),
    ]
    for spr, xy in spots:
        paste(im, spr, xy)
    decor = {
        "rock_large.png": (175, 455),
        "rock_medium.png": (145, 610),
        "rock_small.png": (520, 705),
        "rock_half_water.png": (300, 500),
        "lily_a.png": (250, 520),
        "lily_b.png": (330, 575),
        "lily_c.png": (210, 600),
        "lily_flower_a.png": (290, 545),
        "lily_flower_b.png": (380, 620),
        "driftwood_in_water.png": (360, 500),
        "pebbles.png": (610, 690),
        "mud_patch.png": (500, 735),
    }
    for name, xy in decor.items():
        paste(im, Image.open(DECOR / name).convert("RGBA"), xy)
    rapids = scaled("/workspace/parynochia-art/water/tileset/extras/rapids_rock.png", 2.1)
    ford = scaled("/workspace/parynochia-art/water/tileset/extras/ford_stepping_stones.png", 1.7)
    paste(im, rapids, (1085, 300))
    paste(im, ford, (968, 148))
    p = peasant()
    paste(im, p, (690, 690))
    return im

def save_gif(frames, path, duration=160):
    frames[0].save(path, save_all=True, append_images=frames[1:], duration=duration, loop=0, disposal=2)

def export_overlays():
    flow_dir = OUT / "flow"
    still_dir = OUT / "still"
    flow_dir.mkdir(exist_ok=True)
    still_dir.mkdir(exist_ok=True)
    size = 128
    yy, xx = np.mgrid[0:size, 0:size]
    for d in range(DIRS):
        for fr in range(FRAMES):
            dash = streaks(d * math.pi / 4, fr, xx, yy)
            arr = np.zeros((size, size, 4), np.uint8)
            arr[dash] = W3
            Image.fromarray(arr).save(flow_dir / f"flow_d{d}_f{fr}.png")
    for fr in range(4):
        arr = np.zeros((size, size, 4), np.uint8)
        cellx = np.mod(xx + fr * 2, 28)
        celly = np.mod(yy + (fr % 2), 18)
        spark = (celly == 0) & (cellx < 4) & (np.mod(xx // 28 + yy // 18, 2) == 0)
        arr[spark] = W3
        cellx2 = np.mod(xx + 11 + fr, 34)
        celly2 = np.mod(yy + 7, 22)
        spark2 = (celly2 == 0) & (cellx2 < 3) & (np.mod(xx // 34 + yy // 22, 4) == 1)
        arr[spark2] = W3
        Image.fromarray(arr).save(still_dir / f"still_f{fr}.png")

def export_layers(water):
    shore, deep, wp, deepm, q, f, sd = paint_base(water)
    H, W = wp.shape
    tiles = OUT / "tiles"
    opaque = OUT / "opaque_grass_v3"
    tiles.mkdir(exist_ok=True)
    opaque.mkdir(exist_ok=True)
    Image.fromarray(shore).save(tiles / "shore_layer.png")
    Image.fromarray(deep).save(tiles / "deep_overlay.png")
    mask = np.zeros((H, W, 4), np.uint8)
    mask[wp] = (255, 255, 255, 255)
    Image.fromarray(mask).save(tiles / "water_mask.png")
    grass = np.array(grass_canvas(W, H)).copy()
    sm = shore[:, :, 3] > 0
    grass[sm] = shore[sm]
    Image.fromarray(grass).save(opaque / "shore_layer_grass_v3.png")
    # slice display tiles for inspection; these are scene slices, not a corner atlas
    sliced = OUT / "scene_slices"
    sliced.mkdir(exist_ok=True)
    rows = H // CELL
    cols = W // CELL
    count = 0
    for j in range(rows):
        for i in range(cols):
            tile = shore[j*CELL:(j+1)*CELL, i*CELL:(i+1)*CELL]
            if tile[:, :, 3].any():
                Image.fromarray(tile).save(sliced / f"shore_{i:02d}_{j:02d}.png")
                count += 1
    return q, count

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    water = np.load("/tmp/water_mask.npy").astype(bool)
    np.save(OUT / "scene_mask.npy", water)
    q, nslice = export_layers(water)
    export_overlays()

    rapids = scaled("/workspace/parynochia-art/water/tileset/extras/rapids_rock.png", 2.1)
    ford = scaled("/workspace/parynochia-art/water/tileset/extras/ford_stepping_stones.png", 1.7)
    ex = OUT / "extras"
    ex.mkdir(exist_ok=True)
    rapids.save(ex / "rapids_rock.png")
    ford.save(ex / "ford_stepping_stones.png")

    frames = []
    for fr in range(12):
        base, *_ = compose(water, fr, True)
        frames.append(decorate(base, fr))
    scene = frames[0]
    big = scene.resize((scene.width * 2, scene.height * 2), Image.Resampling.NEAREST)
    big.save(OUT / "water_scene_v2_2x.png")
    scene.save(OUT / "water_scene_v2_1x.png")
    gif_frames = [fr.resize((fr.width * 2, fr.height * 2), Image.Resampling.NEAREST) for fr in frames]
    save_gif(gif_frames, OUT / "water_scene_v2_2x.gif", 160)

    v1 = Image.open("/workspace/parynochia-art/water/tileset/water_scene_2x.png").convert("RGBA")
    # river crop at 2x
    box = (1500, 0, 2500, 1100)
    c1 = v1.crop(box)
    c2 = big.crop(box)
    gap = 16
    side = Image.new("RGBA", (c1.width * 2 + gap, c1.height), (24, 28, 22, 255))
    side.paste(c1, (0, 0))
    side.paste(c2, (c1.width + gap, 0))
    side.save(OUT / "water_river_v1_vs_v2_2x.png")

    # sheet of flow directions
    sheet = Image.new("RGBA", (128 * FRAMES, 128 * DIRS), (0, 0, 0, 0))
    for d in range(DIRS):
        for fr in range(FRAMES):
            im = Image.open(OUT / "flow" / f"flow_d{d}_f{fr}.png")
            sheet.paste(im, (fr * 128, d * 128))
    sheet.resize((sheet.width * 2, sheet.height * 2), Image.Resampling.NEAREST).save(OUT / "flow_sheet_2x.png")

    meta = {
        "name": "Wanderhold water tileset v2",
        "review_only": True,
        "cell_px": 32,
        "world_tile_px": 64,
        "display_offset_px": 16,
        "corner_levels": LEVELS,
        "mask_blur_radius_cells": BLUR,
        "corner_order": ["NW", "NE", "SW", "SE"],
        "corner_code": "NW + 8*NE + 64*SW + 512*SE, each corner 0..7",
        "render": "chunk",
        "reason": "A thick bank uses distance to the shoreline, which depends on neighbouring corners. A tile keyed only by its own 4 corners cannot keep that bank continuous.",
        "flow_directions": 8,
        "flow_frames": FRAMES,
        "still_frames": 4,
        "direction_index": {
            "0": "east",
            "1": "north-east",
            "2": "north",
            "3": "north-west",
            "4": "west",
            "5": "south-west",
            "6": "south",
            "7": "south-east"
        },
        "ground": "grass_v3",
        "scene_slices": nslice,
    }
    (OUT / "tileset.json").write_text(json.dumps(meta, indent=2) + "\n")
    print("slices", nslice, "levels", sorted(set(q.ravel().tolist())))

if __name__ == "__main__":
    main()
