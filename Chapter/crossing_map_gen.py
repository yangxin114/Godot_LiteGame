"""Bootstrap for Chapter/CrossingTiles.tres and Chapter/Crossing/Core/CrossingMap.tscn.

Re-running overwrites both files. Edit the scene in the Godot editor afterwards
instead of regenerating. Run from the project root:
    python -I Chapter/crossing_map_gen.py
"""
import base64, math, random, struct, sys
from collections import deque
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
TILE = 32
COLS, ROWS = 48, 36            # 1536 x 1152
SRC_GROUND, SRC_VILLAGE, SRC_PROPS = 0, 1, 2

# ink_village.png crops are aligned to the 32px grid: (column, row).
ASPHALT = [(20, 12), (12, 13), (26, 13), (22, 20)]
DASH_H = (20, 17)
DASH_V = (23, 9)
STONE = [(9, 21), (38, 22)]
PAVING = [(10, 31), (36, 29)]
CANOPY = [(1, 17), (0, 17)]
DARK = (22, 6)
GRASS = [(10, 19), (36, 18), (34, 14), (26, 20)]
PUDDLE = [(11, 22), (35, 30)]
ROOF_PILE = (11, 28)
PINE, ROCK, CAR, SHRINE, LANTERN, BOOTH = (2, 0), (3, 0), (1, 0), (0, 0), (0, 1), (3, 1)

START = (760, 930)
SITES = [(323, 329), (1188, 914), (248, 956), (783, 331), (465, 530), (1080, 710), (409, 762), (980, 450), (665, 688), (1200, 525)]
# Straight walks the automated route test follows, plus the waiting circle before the boss.
CORRIDORS = [((760, 930), (323, 329)), ((323, 329), (1188, 914)), ((1188, 914), (783, 331))]
CIRCLE = ((775, 585), 200)


def cell_of(p):
    return (int(p[0]) // TILE, int(p[1]) // TILE)


def centre(c):
    return ((c[0] + .5) * TILE, (c[1] + .5) * TILE)


def seg_dist(p, a, b):
    ax, ay = a; bx, by = b; px, py = p
    dx, dy = bx - ax, by - ay
    t = max(0, min(1, ((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy)))
    return math.hypot(px - ax - t * dx, py - ay - t * dy)


def keep_clear(p, extra=0, sites=True):
    """Positions that must stay walkable: sites, start, scripted corridors."""
    if math.hypot(p[0] - START[0], p[1] - START[1]) < 56 + extra:
        return True
    if sites:
        for s in SITES:
            if math.hypot(p[0] - s[0], p[1] - s[1]) < 72 + extra:
                return True
    for a, b in CORRIDORS:
        if seg_dist(p, a, b) < 46 + extra:
            return True
    (cx, cy), cr = CIRCLE
    if abs(math.hypot(p[0] - cx, p[1] - cy) - cr) < 46 + extra:
        return True
    return False


class Layer:
    def __init__(self):
        self.cells = {}

    def put(self, c, src, atlas):
        self.cells[c] = (src, atlas[0], atlas[1])

    def rect(self, x0, y0, x1, y1, src, atlas):
        for x in range(x0, x1 + 1):
            for y in range(y0, y1 + 1):
                self.put((x, y), src, atlas)

    def data(self):
        out = bytearray(b"\0\0")
        for (x, y) in sorted(self.cells, key=lambda k: (k[1], k[0])):
            src, ax, ay = self.cells[(x, y)]
            out += struct.pack("<6h", x, y, src, ax, ay, 0)
        return 'PackedByteArray("%s")' % base64.b64encode(bytes(out)).decode()


def build(seed=7):
    rng = random.Random(seed)
    ground, road, walls, props, clutter = Layer(), Layer(), Layer(), Layer(), Layer()

    # Base: flagstone (ground.png) variants everywhere.
    for x in range(COLS):
        for y in range(ROWS):
            ground.put((x, y), SRC_GROUND, (rng.randrange(5), rng.randrange(5)))
    # Light concrete forecourt in front of the toll gate.
    ground.rect(14, 8, 34, 11, SRC_VILLAGE, PAVING[0])
    for x in range(14, 35):
        for y in range(8, 12):
            if rng.random() < .3:
                ground.put((x, y), SRC_VILLAGE, PAVING[1])

    def road_cell(x, y):
        r = rng.random()
        road.put((x, y), SRC_VILLAGE, GRASS[rng.randrange(len(GRASS))] if r < .06 else PUDDLE[rng.randrange(2)] if r < .085 else ASPHALT[rng.randrange(len(ASPHALT))])

    # Roads: yellow dashes along the centre line.
    for x, y in [(x, y) for x in range(24, 27) for y in range(2, 34)] + [(x, y) for x in range(2, 46) for y in range(17, 20)] \
            + [(x, y) for x in range(2, 24) for y in range(9, 11)] + [(x, y) for x in range(8, 23) for y in range(12, 14)] \
            + [(x, y) for x in list(range(8, 10)) + list(range(21, 23)) for y in range(14, 18)] \
            + [(x, y) for x in range(28, 43) for y in range(20, 22)] + [(x, y) for x in list(range(28, 30)) + list(range(41, 43)) for y in range(22, 28)] \
            + [(x, y) for x in range(28, 43) for y in range(27, 29)] + [(x, y) for x in range(7, 9) for y in range(20, 29)]:
        road_cell(x, y)
    for y in range(2, 34):
        road.put((25, y), SRC_VILLAGE, DASH_V if y % 2 == 0 else ASPHALT[1])
    for x in range(2, 46):
        road.put((x, 18), SRC_VILLAGE, DASH_H if x % 2 == 1 else ASPHALT[2])

    # Forest border and corner woods.
    def forest(x0, y0, x1, y1, density=1.0):
        for x in range(x0, x1 + 1):
            for y in range(y0, y1 + 1):
                if density >= 1 or rng.random() < density:
                    walls.put((x, y), SRC_VILLAGE, CANOPY[rng.randrange(2)])
    forest(0, 0, 47, 1); forest(0, 34, 47, 35); forest(0, 0, 1, 35); forest(46, 0, 47, 35)
    forest(2, 2, 12, 3); forest(2, 2, 7, 8, .8); forest(36, 2, 45, 3); forest(38, 4, 45, 8, .7)
    forest(2, 31, 6, 33, .85); forest(43, 29, 45, 33, .85); forest(36, 30, 42, 33, .6)
    forest(2, 12, 4, 16, .6); forest(2, 25, 4, 26, .6)
    # Toll gate building with the closed passage, shrine base.
    walls.rect(13, 4, 35, 7, SRC_VILLAGE, STONE[0])
    walls.rect(24, 4, 26, 7, SRC_VILLAGE, DARK)
    walls.rect(3, 27, 5, 29, SRC_VILLAGE, STONE[1])
    # Bridge railings.
    walls.rect(2, 8, 8, 8, SRC_VILLAGE, STONE[0]); walls.rect(2, 11, 8, 11, SRC_VILLAGE, STONE[1])

    # Fixed props.
    for c, atlas in [((19, 8), BOOTH), ((31, 8), BOOTH), ((22, 8), LANTERN), ((28, 8), LANTERN),
                     ((4, 28), SHRINE), ((39, 27), BOOTH), ((34, 29), CAR), ((37, 12), CAR), ((16, 29), CAR),
                     ((12, 8), ROCK), ((35, 11), ROCK)]:
        props.put(c, SRC_PROPS, atlas)

    # Scattered pines/rocks along the woods and inside blocks, never on roads or corridors.
    candidates = []
    for x in range(COLS):
        for y in range(ROWS):
            if (x, y) in road.cells or (x, y) in walls.cells or (x, y) in props.cells or (x, y) in ground.cells and ground.cells[(x, y)][1:] in GRASS:
                continue
            near_wood = any((x + dx, y + dy) in walls.cells and walls.cells[(x + dx, y + dy)][2] in (17,) for dx in (-1, 0, 1) for dy in (-1, 0, 1))
            if near_wood or (x * 7 + y * 13) % 11 == 0:
                candidates.append((x, y))
    rng.shuffle(candidates)
    blocked = set(walls.cells) | set(props.cells)

    def connected():
        seen = {cell_of(START)}
        queue = deque([cell_of(START)])
        while queue:
            x, y = queue.popleft()
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                n = (x + dx, y + dy)
                if 0 <= n[0] < COLS and 0 <= n[1] < ROWS and n not in seen and n not in blocked:
                    seen.add(n); queue.append(n)
        return all(cell_of(s) in seen for s in SITES)

    assert connected(), "sites must be reachable before scattering"
    placed = 0
    for c in candidates:
        if placed >= 46:
            break
        p = centre(c)
        if keep_clear(p) or any((c[0] + dx, c[1] + dy) in props.cells for dx in (-1, 0, 1) for dy in (-1, 0, 1)):
            continue
        atlas = PINE if rng.random() < .62 else ROCK
        # Break up the line of identical silhouettes along the perimeter.
        x,y=c
        if y==33 or x in (2,45):
            if (x+3*y)%5==0: continue
            shift=1+(x*7+y*3)%3
            candidate=(x, y-shift) if y==33 else (x+shift*(1 if x==2 else -1),y)
            if candidate not in road.cells and not keep_clear(centre(candidate),extra=12) and not any(
                (candidate[0]+dx,candidate[1]+dy) in blocked for dx in (-1,0,1) for dy in (-1,0,1)):
                c=candidate
        props.put(c, SRC_PROPS, atlas); blocked.add(c)
        if not connected():
            del props.cells[c]; blocked.discard(c); continue
        placed += 1

    # Breakable clutter: roof-tile piles and rock piles along road edges and plazas.
    piles = [(12, 11), (36, 11), (9, 11), (6, 20), (9, 24), (3, 21), (23, 12), (23, 15), (27, 20), (30, 18 + 3),
             (43, 24), (40, 25), (30, 29), (26, 30), (14, 20), (12, 26), (19, 26), (33, 13), (44, 16), (2, 20),
             (16, 12), (27, 13), (43, 21), (36, 24), (7, 19), (22, 31), (13, 31), (25, 31)]
    for c in piles:
        if c in blocked or c in road.cells or keep_clear(centre(c), sites=False):
            continue
        if any((c[0] + dx, c[1] + dy) in props.cells for dx in (-1, 0, 1) for dy in (-1, 0, 1)):
            continue
        clutter.put(c, SRC_VILLAGE, ROOF_PILE); blocked.add(c)
        if not connected():
            del clutter.cells[c]; blocked.discard(c)
    assert connected()
    assert all(cell_of(s) not in blocked for s in SITES)
    # Mirrors the runtime checks: task points, scripted straight walks and the waiting circle need a 12px corridor.
    def clear(p):
        x0, y0 = int(p[0] // TILE), int(p[1] // TILE)
        return all(math.hypot((cx + .5) * TILE - p[0], (cy + .5) * TILE - p[1]) > 12 + 22.7 or (cx, cy) not in blocked
                   for cx in range(max(0, x0 - 1), min(COLS, x0 + 2)) for cy in range(max(0, y0 - 1), min(ROWS, y0 + 2)))
    for s in SITES + [START]:
        assert clear(s), s
    for a, b in CORRIDORS:
        for i in range(101):
            assert clear((a[0] + (b[0] - a[0]) * i / 100, a[1] + (b[1] - a[1]) * i / 100)), (a, b, i)
    for i in range(72):
        assert clear((CIRCLE[0][0] + math.cos(i / 72 * 6.283) * CIRCLE[1], CIRCLE[0][1] + math.sin(i / 72 * 6.283) * CIRCLE[1])), i
    return ground, road, walls, props, clutter


def tileset():
    lines = ['[gd_resource type="TileSet" load_steps=7 format=3]', '',
             '[ext_resource type="Texture2D" path="res://Chapter/ground.png" id="1_ground"]',
             '[ext_resource type="Texture2D" path="res://Chapter/ink_village.png" id="2_village"]',
             '[ext_resource type="Texture2D" path="res://Asserts/Crossing/props.png" id="3_props"]', '']
    full = "PackedVector2Array(-16, -16, 16, -16, 16, 16, -16, 16)"
    solid = lambda key: [f"{key}/physics_layer_0/polygon_0/points = {full}"]

    lines += ['[sub_resource type="TileSetAtlasSource" id="TileSetAtlasSource_ground"]', 'texture = ExtResource("1_ground")', 'texture_region_size = Vector2i(32, 32)']
    for y in range(5):
        for x in range(5):
            lines.append(f"{x}:{y}/0 = 0")
    lines.append("")
    lines += ['[sub_resource type="TileSetAtlasSource" id="TileSetAtlasSource_village"]', 'texture = ExtResource("2_village")', 'texture_region_size = Vector2i(32, 32)']
    walkable = ASPHALT + [DASH_H, DASH_V] + GRASS + PUDDLE + PAVING + [ROOF_PILE]
    for (x, y) in walkable:
        lines.append(f"{x}:{y}/0 = 0")
    lines.append(f"{ROOF_PILE[0]}:{ROOF_PILE[1]}/0/physics_layer_0/polygon_0/points = PackedVector2Array(-13, -4, 13, -4, 13, 14, -13, 14)")
    for (x, y) in STONE + CANOPY + [DARK]:
        lines.append(f"{x}:{y}/0 = 0"); lines += solid(f"{x}:{y}/0")
    lines.append("")
    lines += ['[sub_resource type="TileSetAtlasSource" id="TileSetAtlasSource_props"]', 'texture = ExtResource("3_props")',
              'texture_region_size = Vector2i(64, 64)']
    for (x, y) in [PINE, ROCK, CAR, SHRINE, LANTERN, BOOTH]:
        lines.append(f"{x}:{y}/0 = 0"); lines += solid(f"{x}:{y}/0")
    lines.append("")
    lines += ['[resource]', 'tile_size = Vector2i(32, 32)', 'physics_layer_0/collision_layer = 16', 'physics_layer_0/collision_mask = 0',
              'sources/0 = SubResource("TileSetAtlasSource_ground")', 'sources/1 = SubResource("TileSetAtlasSource_village")',
              'sources/2 = SubResource("TileSetAtlasSource_props")', '']
    return "\n".join(lines)


def scene(layers):
    out = ['[gd_scene load_steps=4 format=3]', '',
           '[ext_resource type="Script" path="res://Chapter/Crossing/Core/CrossingMap.cs" id="1_script"]',
           '[ext_resource type="TileSet" path="res://Chapter/CrossingTiles.tres" id="2_tiles"]', '',
           '[ext_resource type="Script" path="res://Chapter/TerrainInk.gd" id="3_ink"]', '',
           '[node name="CrossingMap" type="Node2D"]', 'z_index = -1', 'script = ExtResource("1_script")', '']
    ground, road, walls, props, clutter = layers
    for name, layer in zip(["Ground", "Road", "Walls", "Clutter", "Props"], [ground,road,walls,clutter,props]):
        if name=="Props":
            out += ['[node name="TerrainInk" type="Node2D" parent="."]','script = ExtResource("3_ink")','']
        out += [f'[node name="{name}" type="TileMapLayer" parent="."]']
        if name=="Props":
            out.append("self_modulate = Color(0.85, 0.92, 0.96, 1)")
        out += [f'tile_map_data = {layer.data()}',
                'tile_set = ExtResource("2_tiles")', '']
    return "\n".join(out)


def preview(layers, path):
    village = Image.open(ROOT / "Chapter/ink_village.png").convert("RGBA")
    ground = Image.open(ROOT / "Chapter/ground.png").convert("RGBA")
    props = Image.open(ROOT / "Asserts/Crossing/props.png").convert("RGBA")
    img = Image.new("RGBA", (COLS * TILE, ROWS * TILE))
    for layer in layers:
        for (x, y), (src, ax, ay) in layer.cells.items():
            if src == SRC_GROUND:
                tile = ground.crop((ax * 32, ay * 32, ax * 32 + 32, ay * 32 + 32)); at = (x * 32, y * 32)
            elif src == SRC_VILLAGE:
                tile = village.crop((ax * 32, ay * 32, ax * 32 + 32, ay * 32 + 32)); at = (x * 32, y * 32)
            else:
                tile = props.crop((ax * 64, ay * 64, ax * 64 + 64, ay * 64 + 64)); at = (x * 32 - 16, y * 32 - 16)
            img.alpha_composite(tile, at)
    img.convert("RGB").save(path)


if __name__ == "__main__":
    layers = build()
    (ROOT / "Chapter/CrossingTiles.tres").write_text(tileset(), encoding="utf-8", newline="\n")
    (ROOT / "Chapter/Crossing/Core/CrossingMap.tscn").write_text(scene(layers), encoding="utf-8", newline="\n")
    preview(layers, ROOT / ".gpt-test/map_preview.png")
    print("cells", [len(l.cells) for l in layers])
