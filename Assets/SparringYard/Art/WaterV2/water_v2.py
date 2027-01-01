#!/usr/bin/env python3
"""Parynochia water tileset v2 chunk renderer. Review only; does not touch git."""
import math
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

OUT = Path("/workspace/parynochia-art/water/tileset_v2")
CELL = 32
LEVELS = 8
BLUR = 1.0
PERIOD = 4

def C(h):
    return tuple(int(h[i:i+2], 16) for i in (0, 2, 4)) + (255,)

W0, W1, W2, W3 = [C(h) for h in ("1d2f38", "2c4a55", "426b72", "6a9294")]
S0, S1, S2, S3, S4 = [C(h) for h in ("2e2219", "4a3526", "6b4c33", "8f6a45", "b08a5c")]
G2, G3, PINE = C("4a5a2a"), C("657a38"), C("456043")
STONE = [C(h) for h in ("4a4d52", "6b6e70", "92938c", "bcb9a8")]

def periodic_noise(h, w, scale, seed, period_px):
    rng = np.random.default_rng(seed)
    cells = period_px // scale
    g = rng.uniform(-1, 1, (cells, cells))
    ys = np.arange(h) / scale
    xs = np.arange(w) / scale
    y0 = np.floor(ys).astype(int)
    x0 = np.floor(xs).astype(int)
    fy = ys - y0
    fx = xs - x0
    fy = fy * fy * (3 - 2 * fy)
    fx = fx * fx * (3 - 2 * fx)
    y0m = np.mod(y0, cells); x0m = np.mod(x0, cells)
    y1m = np.mod(y0 + 1, cells); x1m = np.mod(x0 + 1, cells)
    a = g[y0m][:, x0m]; b = g[y0m][:, x1m]
    c = g[y1m][:, x0m]; d = g[y1m][:, x1m]
    top = a + (b - a) * fx[None, :]
    bot = c + (d - c) * fx[None, :]
    return top + (bot - top) * fy[:, None]

def corner_field(mask):
    rows, cols = mask.shape
    H = (rows - 1) * CELL
    W = (cols - 1) * CELL
    ys = np.arange(H) / CELL
    xs = np.arange(W) / CELL
    y0 = np.clip(np.floor(ys).astype(int), 0, rows - 2)
    x0 = np.clip(np.floor(xs).astype(int), 0, cols - 2)
    fy = (ys - y0)[:, None]
    fx = (xs - x0)[None, :]
    m = mask.astype(float)
    a = m[y0][:, x0]
    b = m[y0][:, x0 + 1]
    c = m[y0 + 1][:, x0]
    d = m[y0 + 1][:, x0 + 1]
    return a * (1 - fx) * (1 - fy) + b * fx * (1 - fy) + c * (1 - fx) * fy + d * fx * fy

def distance_to(mask):
    """Signed distance: positive inside True pixels, negative outside."""
    h, w = mask.shape
    pad = np.pad(mask, 1, mode="edge")
    edge = np.zeros_like(mask)
    for dy, dx in ((0, 1), (2, 1), (1, 0), (1, 2)):
        edge |= mask != pad[dy:dy + h, dx:dx + w]
    by, bx = np.nonzero(edge)
    if len(by) == 0:
        return np.full(mask.shape, 999.0 if mask.all() else -999.0, np.float32)
    yy, xx = np.mgrid[0:h, 0:w]
    pts = np.stack([yy.ravel(), xx.ravel()], axis=1).astype(np.float32)
    result = np.empty(len(pts), np.float32)
    boundary = np.stack([by, bx], axis=1).astype(np.float32)
    for i in range(0, len(pts), 256):
        p = pts[i:i + 256]
        d = (p[:, None, 0] - boundary[None, :, 0]) ** 2 + (p[:, None, 1] - boundary[None, :, 1]) ** 2
        result[i:i + 256] = np.sqrt(d.min(axis=1))
    result = result.reshape(h, w)
    return np.where(mask, result + 0.5, -result - 0.5)

def blur01(a, radius):
    im = Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))
    return np.array(im.filter(ImageFilter.GaussianBlur(radius))).astype(float) / 255.0

def smooth_levels(water, radius=BLUR, levels=LEVELS):
    """Blur the binary data mask, then quantize each data cell to 0..levels-1."""
    b = blur01(water.astype(float), radius)
    q = np.round(b * (levels - 1)).astype(np.int16)
    return q, q.astype(float) / (levels - 1)

def grass_canvas(W, H):
    tiles = [Image.open(f"/workspace/parynochia-art/tiles/grass_v3/grass_base_{i:02d}.png").convert("RGBA") for i in range(1, 9)]
    g = Image.new("RGBA", (W, H))
    for ty, y in enumerate(range(0, H, 64)):
        for tx, x in enumerate(range(0, W, 64)):
            g.paste(tiles[(tx * 3 + ty * 5) % len(tiles)], (x, y))
    return g

def build_fields(water):
    q, qf = smooth_levels(water)
    f0 = corner_field(qf)
    H, W = f0.shape
    period = PERIOD * CELL
    n = periodic_noise(H, W, 32, 3, period) + 0.35 * periodic_noise(H, W, 16, 9, period)
    ew = np.clip(1 - np.abs(f0 - 0.5) / 0.48, 0, 1)
    f = f0 + 0.055 * n * ew
    wp = f >= 0.5
    sd = distance_to(wp)
    return q, f, wp, sd

def paint_base(water):
    q, f, wp, sd = build_fields(water)
    H, W = f.shape
    period = PERIOD * CELL
    land_d = -sd
    water_d = sd
    n3 = periodic_noise(H, W, 32, 4, period)
    n2 = periodic_noise(H, W, 16, 8, period)
    n1 = periodic_noise(H, W, 8, 12, period)
    shore = np.zeros((H, W, 4), np.uint8)
    mud = np.clip(15.0 + 2.0 * n3 + 1.1 * n2, 11.5, 18.5)
    # narrow channels: keep bank from swallowing a thin stream, but stay readable
    # (bank is outside water, so it does not eat water; cap outer width slightly on thin gaps)
    bank = (~wp) & (land_d < mud) & (land_d >= 0)
    shore[bank] = S2
    shore[bank & (land_d > 5.0) & (n2 > -0.15)] = S3
    shore[bank & (land_d > 9.5)] = S4
    shore[bank & (land_d < 3.6)] = S1
    shore[bank & (land_d < 1.5)] = S0
    sgy, sgx = np.gradient(f)
    facing = sgy / (np.hypot(sgy, sgx) + 1e-6)
    far = facing > 0.22
    shore[bank & far & (land_d < 6.0) & (land_d >= 1.5)] = S1
    shore[bank & far & (land_d < 1.5)] = S0
    # pebbles
    peb = bank & (land_d > 3.5) & (land_d < mud - 1.5) & (n1 > 0.74)
    shore[peb] = STONE[1]
    shore[peb & (n2 > 0.25)] = STONE[2]

    shore[wp] = W2
    # light shallows band just inside the waterline
    shore[wp & (water_d < 3.4)] = W3
    shore[wp & far & (water_d < 1.3)] = W0

    tuft = (~wp) & (land_d >= mud) & (land_d < mud + 4.2) & (n1 > 0.38)
    shore[tuft] = G2
    shore[tuft & (n3 > 0.0)] = G3
    shore[tuft & (n1 > 0.72)] = PINE
    # a few tufts breaking into the outer mud
    bite = bank & (land_d > mud - 2.2) & (n1 > 0.62) & (n2 > 0.2)
    shore[bite] = G2

    # deep water: distance from shore, contour smoothed so the deep edge is not stepped
    deep_bin = ((water_d > 20.0) & wp).astype(float)
    db = blur01(deep_bin, 3.2)
    wob = 0.10 * periodic_noise(H, W, 32, 7, period) + 0.05 * periodic_noise(H, W, 16, 11, period)
    deep = wp & ((db + wob) > 0.5) & (water_d > 12.0)
    deep_ov = np.zeros((H, W, 4), np.uint8)
    deep_ov[deep] = W1
    # soft lighter lip just outside deep, already shallow; darken a 1px inner edge slightly? keep W1
    return shore, deep_ov, wp, deep, q, f, sd

def lake_mask_from_water(water):
    """Largest water component is treated as the lake for flow targeting if needed."""
    return water

def geodesic_to_lake(wp, lake_px):
    H, W = wp.shape
    dist = np.full((H, W), 1e6, np.float32)
    dq = deque()
    ys, xs = np.nonzero(lake_px & wp)
    for y, x in zip(ys, xs):
        dist[y, x] = 0
        dq.append((y, x))
    while dq:
        y, x = dq.popleft()
        nd = dist[y, x] + 1
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < H and 0 <= nx < W and wp[ny, nx] and nd < dist[ny, nx]:
                dist[ny, nx] = nd
                dq.append((ny, nx))
    return dist

def flow_direction_field(wp, lake_px):
    """Downstream direction: toward decreasing geodesic distance to the lake, snapped to 8 directions.
    Returns angle index 0..7, where 0 is east, increasing counter-clockwise in math, but image y is down.
    Also returns flow weight 0..1.
    """
    geo = geodesic_to_lake(wp, lake_px)
    # smooth geo a bit
    g = geo.copy()
    g[g > 1e5] = np.nan
    # fill land with nearest? gradient only inside
    filled = geo.copy()
    filled[filled > 1e5] = 0
    gy, gx = np.gradient(filled.astype(float))
    # downstream is negative gradient
    dx = -gx
    dy = -gy
    ang = np.arctan2(-dy, dx)  # image y down; use screen angle clockwise? we'll define 0=east, 1=NE visually up-right
    # screen: dy positive is down. atan2(-dy, dx) makes up positive.
    idx = np.mod(np.round(ang / (math.pi / 4)).astype(int), 8)
    # weight: rivers have geo > 0; lake interior geo==0 -> still
    weight = np.clip(geo / 48.0, 0, 1)
    weight[~wp] = 0
    weight[geo > 1e5] = 0
    return idx, weight, geo
