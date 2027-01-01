# Parynochia water tileset v2 (review only)

Polish pass on v1: smoother river banks, a thicker muddy bank, and flow that follows the current. v1 stays in `../tileset/`. Nothing here is committed or pushed.

## What changed from v1

- River banks no longer read as sawtooth zigzags. The binary water mask is blurred before the shoreline is traced, so diagonal runs join into gently wavy lines.
- The odd lobe where the river met the lake is gone.
- The bank is thicker, closer to pond_kit_v2: outer mud, mid mud, inner mud, a wet dark line at the waterline, then the light shallows band. Grass tufts break the outer mud edge.
- Flow streaks follow the channel. There are 8 directions and 6 frames. Still lake water keeps a short horizontal shimmer, 4 frames.
- The deep-water edge is smoothed instead of stepping along cells.
- Rapids and ford stones are larger and easier to read.
- Opaque ground and mockups use grass_v3. Transparent shore and deep layers are kept.

## Grid

Same dual grid as v1.

- World stores water or land on a **32 px data grid**.
- One world tile is 64 px, so one world tile is 2×2 data cells.
- Display tiles are 32 px and **offset by 16 px**, so each display tile sits across four data-cell centres.
- A 1-cell river is about 32 px wide. A 2-cell river is about one world tile wide.

## Smoothing the mask (for Scriptor)

Do this before any corner lookup:

1. Take the binary data mask (1 = water, 0 = land).
2. Gaussian-blur it with radius **1.0 data cell**. Radius 1.4 disconnects and shrinks the thin stream and over-rounds the lake. Radius 1.0 keeps the stream connected and removes the diagonal stairs.
3. Quantize each blurred data cell to **8 levels**, 0..7:
   `level = round(blurred * 7)`.
   Fewer levels bring the stairs back. 8 levels is close to the continuous blur and stays smooth on diagonals.
4. Store the 8-level value on each data cell. Neighbouring display tiles share those corner values, so the shoreline stays continuous across joins.

Corner order is NW, NE, SW, SE. Each corner is 0..7.

`corner_code = NW + 8*NE + 64*SW + 512*SE`

That is 8^4 = 4096 corner combinations, before variants.

Inside a display tile, bilinearly interpolate the four corner levels (each divided by 7). Water is where that field is at least 0.5. A small organic wobble is added only near the shoreline, low amplitude, from noise that repeats every 4 display tiles, so joins stay continuous.

## Why this is a chunk render, not a finite 4-corner atlas

The thick bank is painted from **true distance to the shoreline**, about 11.5 to 18.5 px of mud outside the water. That distance depends on shoreline farther away than the tile's own four corners. A tile keyed only by its four corners leaves gaps or spikes in the bank. Matching the global distance needs about a 32 px halo, which is a 4×4 corner neighbourhood. At 8 levels that neighbourhood is too large to ship as an atlas.

So v2 paints a **chunk**: the whole local mask is smoothed, the shoreline field is built, then bank, shallows, and deep water are painted from distance. `tiles/shore_layer.png` and `tiles/deep_overlay.png` are that chunk for the review map. `scene_slices/` are 32 px crops of this scene only. They are not reusable autotiles.

For the game, render water in chunks (or a sliding window) with a halo of at least one data cell, preferably 32 px, and do not try to stamp independent 4-corner tiles for the thick bank.

Suggested chunk steps:

1. Read the data mask for the chunk plus a halo.
2. Blur radius 1.0 and quantize to 8 levels.
3. Build the offset display field and threshold at 0.5, with the low shoreline wobble.
4. Compute signed distance to that shoreline.
5. Paint the bank on land by distance, water and shallows inside, then the deep overlay.
6. Composite flow or still shimmer only on water pixels.

## Bank paint

On land, distance from the shore:

- outer mud, light `b08a5c` / `8f6a45`
- mid mud `6b4c33`
- inner mud `4a3526`
- wet dark line `2e2219` at the waterline
- a few stone pebbles in the mud
- grass tufts `4a5a2a`, `657a38`, `456043` just outside the mud, and a few bites into the outer mud

Inside water:

- light shallows `6a9294` just inside the waterline
- shallow water `426b72`
- deep water `2c4a55`

The bank sits on land, so it does not eat the water of a narrow river. It stays readable beside a 1-cell stream.

Deep water is where distance from shore is large. The deep/shallow contour is blurred (radius about 3.2 px) and given a small wobble, and it is kept only where water is still clearly away from the bank. That removes the stepped deep edge.

## Flow

Assets:

- `flow/flow_d{0-7}_f{0-5}.png`: 128×128 transparent streak overlays, 8 directions × 6 frames.
- `still/still_f{0-3}.png`: 128×128 transparent shimmer for still water, 4 frames.
- `flow_sheet_2x.png`: the 8 directions.

Direction index:

| index | direction |
|---|---|
| 0 | east |
| 1 | north-east |
| 2 | north |
| 3 | north-west |
| 4 | west |
| 5 | south-west |
| 6 | south |
| 7 | south-east |

How the review mockup picks a direction:

1. Mark the lake as water whose distance from shore is greater than 34 px.
2. Compute geodesic distance through water to that lake.
3. The along-channel direction is perpendicular to the gradient of distance-to-shore, so it follows the banks instead of cutting across the river.
4. Flip that tangent so it points toward decreasing geodesic distance, i.e. toward the lake. This assumes rivers drain into the lake.
5. Blur the vectors inside water and snap the angle to the nearest of the 8 directions.
6. Flow weight is high in narrow water and fades to 0 as the channel widens into the lake, so the mouth blends into still water. The lake interior uses the shimmer.

How the game should pick direction:

- Best: store a flow direction per data cell when the river path is generated, pointing downstream along the path. Snap it to one of the 8 indices.
- Or store a flow-field gradient per cell and snap that vector the same way.
- If a cell has no stored direction, fall back to the tangent method above.
- Still ponds and lakes, and lake cells, use `still/` instead of `flow/`.
- Animate flow by cycling frames 0..5. The mockup gif uses 12 frames at 160 ms so the 6-frame flow and 4-frame shimmer both loop.
- Draw the chosen overlay clipped to water, and reduce its strength near the lake mouth.

Streaks are short dashes elongated along the flow direction.

## Files

- `water_v2.py`: smoothing, shoreline field, bank, deep water, grass_v3 canvas.
- `export_v2.py`: layers, flow, still shimmer, extras, mockups, comparison, `tileset.json`.
- `tiles/shore_layer.png`: transparent shore, bank, and shallow water.
- `tiles/deep_overlay.png`: transparent deep-water overlay.
- `tiles/water_mask.png`: painted water mask.
- `opaque_grass_v3/shore_layer_grass_v3.png`: shore layer composited on grass_v3.
- `extras/rapids_rock.png`: rapids rock, scaled up from v1.
- `extras/ford_stepping_stones.png`: ford stones, scaled up from v1.
- `water_scene_v2_2x.png`, `water_scene_v2_1x.png`, `water_scene_v2_2x.gif`
- `water_river_v1_vs_v2_2x.png`: same river crop, v1 left, v2 right.

Decorations come from `pond_kit_v2/decor`. The peasant is the existing south idle sprite, for scale.

## Palette

Water and bank colours are the existing pond colours: `1d2f38`, `2c4a55`, `426b72`, `6a9294`, soil `2e2219`, `4a3526`, `6b4c33`, `8f6a45`, `b08a5c`, grass `4a5a2a`, `657a38`, pine `456043`, stone `4a4d52`, `6b6e70`, `92938c`, `bcb9a8`. No new water colours. Opaque mockups also contain the grass_v3 ground colours, and the decorated scene contains pond decor and peasant colours.

## Weak spots

- This is a chunk renderer. It is not a drop-in 16-case tile atlas.
- Flow direction in the mockup assumes the river drains toward the lake. A river leaving a lake needs a stored downstream direction.
- At junctions the snapped direction can turn across the channel for a short stretch.
- The lake shimmer is intentionally quiet and is easy to miss at 1x.
- Grass tufts are small and read mostly at 2x.
- One ford stone sits close to the bank.

## Unity integration

Approved art for the automation test branch. This is a **chunk renderer, not a 4-corner atlas**.

- Runtime assets: `Assets/SparringYard/Resources/World/WaterV2/` (Resources path `World/WaterV2/`).
  - `shore_layer.png` and `deep_overlay.png` are the baked 1280x896 review scene. Use them as references and test data; generate new chunks from the world mask with the algorithm in this folder.
  - `flow/flow_d{0-7}_f{0-5}.png`: reusable 128x128 directional overlays.
  - `still/still_f{0-3}.png`: reusable 128x128 still-water shimmer.
  - `extras/rapids_rock.png` and `extras/ford_stepping_stones.png`: decoration sprites.
  - All are sprites at 64 PPU, point filter, no compression, center pivot. Flow and still textures are readable so chunk code can read their pixels.
- The opaque grass_v3 shore layer is omitted because the transparent layers draw over any current ground at runtime.
- Port `water_v2.paint_base` and `export_v2.flow_field` / `export_v2.compose`. The separate `water_v2.flow_direction_field` is an older implementation and is not used by the approved scene.
- Ponds and lakes use the same shoreline, bank, and depth steps as rivers, but always draw `still/`.
- The bank itself needs a 32 px halo. Deep-water blur and flow smoothing look farther out. Use at least 64 px, and larger if flow smoothing must match exactly, with overlapping data; store river direction during world generation so flow does not depend on a distant lake.
- Use global world coordinates with positive modulo for periodic noise, so chunks meet without seams.
- The baked PNG flow overlays are samples of the analytic `streaks()` pattern and are not guaranteed to repeat seamlessly every 128 px. For seamless animation, port `streaks()` and evaluate it at global coordinates.
- The Python exporter is the original review generator. Its mockup output uses absolute paths from the art workspace and a temporary input mask; the renderer functions themselves are independent of those paths.
