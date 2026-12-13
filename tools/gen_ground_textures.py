"""The 3D mode's ground textures (original graphics): the owner's seamless tiles in
tripo/textures packed into grids that Unity imports as texture arrays.

Towns and overworld: two 4 x 4 grids of 1024 px squares (Resources/Ps23D/ground_c.jpg: colour,
ground_n.jpg: normal map, OpenGL convention, linear). Slot order is Ps2World3D's Ground*
constants; slot 6 is the walkway turned a quarter (the original's up-and-down walkway block),
slots 13-15 are spare.

Dungeons: tripo/textures/dungeon (one 192 px tile a block and dungeon colour) in two 8 x 6 grids
(dungeon_c.jpg, dungeon_n.jpg) and dungeon_slots.txt, a line a slot: tileset, palette, block.
The pipe catwalk is a model instead (tripo/textures/dungeon_catwalk); the ice and the pool's
normal maps are made weaker (the textures' README).

Walls and the rest: tripo/textures/walls (one 128 px tile a block and palette, tiles.csv saying
which) in two 21 x 20 grids (walls_c.jpg, walls_n.jpg) and walls_slots.txt, the same lines.

Every normal map's blue channel holds the tile's height map instead (white = high): the shaders
rebuild the normal's z from its x and y, and darken the low parts with the height.

    python tools/gen_ground_textures.py            (from the repo root)
"""
import os
import sys
from PIL import Image

SLOTS = ["t_grass", "t_drygrass", "t_paving", "t_ruinpaving", "t_snow", "t_walkway", "t_walkway@90",
         "t_river", "o_grass", "o_grassdirt", "o_desert", "o_sea", "o_deepwater"]
SIZE = 1024
# a slot's colours scaled so the 3D ground reads as the original's (measured in the game, 2D beside 3D)
GAIN = {"o_desert": (0.67, 0.66, 1.0)}


def turned_normal(im):
    """A normal map turned a quarter clockwise: the picture and its vectors (right <- up, up <- -right)."""
    r, g, b = im.rotate(-90, expand=True).split()
    return Image.merge("RGB", (g, r.point(lambda v: 255 - v), b))


def with_height(n, h):
    """A normal map (RGB) with the height map (greyscale, same size or resized) in its blue."""
    r, g, _ = n.split()
    return Image.merge("RGB", (r, g, h.convert("L").resize(n.size, Image.LANCZOS)))


def main(root):
    src = os.path.join(root, "tripo", "textures")
    out = os.path.join(root, "unity", "Assets", "PhantasyStar2", "Resources", "Ps23D")
    colour = Image.new("RGB", (SIZE * 4, SIZE * 4), (0, 0, 0))
    normal = Image.new("RGB", (SIZE * 4, SIZE * 4), (128, 128, 255))
    for k, slot in enumerate(SLOTS):
        name, turn = (slot.split("@") + [None])[:2]
        c = Image.open(os.path.join(src, name + ".png")).convert("RGB")
        n = Image.open(os.path.join(src, name + "_normal.png")).convert("RGB")
        h = Image.open(os.path.join(src, name + "_height.png")).convert("L")
        if turn:
            c = c.rotate(-90, expand=True)
            n = turned_normal(n)
            h = h.rotate(-90, expand=True)
        n = with_height(n, h)
        if name in GAIN:
            c = Image.merge("RGB", [ch.point(lambda v, f=f: min(255, round(v * f))) for ch, f in zip(c.split(), GAIN[name])])
        at = ((k % 4) * SIZE, (k // 4) * SIZE)     # Unity's flipbook order: left to right, top to bottom
        colour.paste(c.resize((SIZE, SIZE), Image.LANCZOS), at)
        normal.paste(n.resize((SIZE, SIZE), Image.LANCZOS), at)
    colour.save(os.path.join(out, "ground_c.jpg"), quality=86)
    normal.save(os.path.join(out, "ground_n.jpg"), quality=86)
    print("ground_c.jpg, ground_n.jpg:", len(SLOTS), "slots")


# the dungeon tiles: their type's tileset and block, their dungeon's palette (tripo/textures/dungeon/README.md)
DUNGEON_TYPES = {"plank_floor": (5, 22), "octagon_plate": (5, 48), "machine_grating": (5, 82), "pool_water": (5, 111),
                 "orange_tile_floor": (5, 119), "brick_floor": (6, 10), "cracked_stone_floor": (6, 5), "ice_floor": (6, 1),
                 "crevice_ice_floor": (3, 2), "grass_floor": (3, 1, 50)}   # (more blocks: the same tile on each)
DUNGEON_PALETTES = {"Tube": 9, "Blue_Dam-Roron": 10, "Yellow_Dam": 11, "Green_Dam": 12, "Red_Dam": 13, "Shure-Nido": 14,
                    "Climatrol": 15, "Biosystems": 51, "Control_Twr": 52, "Gaira": 56, "Esper_Mansion": 61, "Noah": 62,
                    "Naval": 63, "Menobe": 64, "Ikuto": 65, "Guaron": 66, "Crevice": 55, "Uzo": 6}
WEAK = {"ice_floor": 0.4, "crevice_ice_floor": 0.4, "pool_water": 0.5}
D, DCOLS, DROWS = 192, 8, 6


def dungeons(root):
    src = os.path.join(root, "tripo", "textures", "dungeon")
    out = os.path.join(root, "unity", "Assets", "PhantasyStar2", "Resources", "Ps23D")
    names = sorted(f[:-4] for f in os.listdir(src)
                   if f.endswith(".png") and not f.endswith(("_height.png", "_normal.png")) and "__" in f)
    names = [n for n in names if n.split("__")[0] in DUNGEON_TYPES]
    assert len(names) <= DCOLS * DROWS, len(names)
    colour = Image.new("RGB", (D * DCOLS, D * DROWS), (0, 0, 0))
    normal = Image.new("RGB", (D * DCOLS, D * DROWS), (128, 128, 255))
    lines = []
    for k, name in enumerate(names):
        kind, where = name.split("__")
        tileset, *blocks = DUNGEON_TYPES[kind]
        for block in blocks:
            lines.append(f"{tileset} {DUNGEON_PALETTES[where]} {block}  {name}")
        at = ((k % DCOLS) * D, (k // DCOLS) * D)
        colour.paste(Image.open(os.path.join(src, name + ".png")).convert("RGB").resize((D, D), Image.LANCZOS), at)
        n = Image.open(os.path.join(src, name + "_normal.png")).convert("RGB").resize((D, D), Image.LANCZOS)
        if kind in WEAK:                                    # x and y towards flat
            f = WEAK[kind]
            r, g, b = n.split()
            n = Image.merge("RGB", (r.point(lambda v: round(128 + (v - 128) * f)), g.point(lambda v: round(128 + (v - 128) * f)), b))
        normal.paste(with_height(n, Image.open(os.path.join(src, name + "_height.png"))), at)
    colour.save(os.path.join(out, "dungeon_c.jpg"), quality=90)
    normal.save(os.path.join(out, "dungeon_n.jpg"), quality=90)
    with open(os.path.join(out, "dungeon_slots.txt"), "w", newline=chr(10)) as f:
        f.write(chr(10).join(lines) + chr(10))
    print("dungeon_c.jpg, dungeon_n.jpg:", len(names), "slots")


W, WCOLS, WROWS = 128, 21, 20


def walls(root):
    import csv
    src = os.path.join(root, "tripo", "textures", "walls")
    out = os.path.join(root, "unity", "Assets", "PhantasyStar2", "Resources", "Ps23D")
    with open(os.path.join(src, "tiles.csv"), newline="", encoding="utf-8") as f:
        rows = sorted(csv.DictReader(f), key=lambda r: (int(r["set"]), int(r["palette"]), int(r["block"])))
    assert len(rows) <= WCOLS * WROWS, len(rows)
    colour = Image.new("RGB", (W * WCOLS, W * WROWS), (0, 0, 0))
    normal = Image.new("RGB", (W * WCOLS, W * WROWS), (128, 128, 255))
    lines = []
    for k, r in enumerate(rows):
        name = r["file"]
        lines.append(f"{r['set']} {r['palette']} {r['block']}  {name}")
        at = ((k % WCOLS) * W, (k // WCOLS) * W)
        colour.paste(Image.open(os.path.join(src, "tiles", name + ".png")).convert("RGB").resize((W, W), Image.LANCZOS), at)
        n = Image.open(os.path.join(src, "maps", name + "_normal.png")).convert("RGB").resize((W, W), Image.LANCZOS)
        normal.paste(with_height(n, Image.open(os.path.join(src, "maps", name + "_height.png"))), at)
    colour.save(os.path.join(out, "walls_c.jpg"), quality=90)
    normal.save(os.path.join(out, "walls_n.jpg"), quality=90)
    with open(os.path.join(out, "walls_slots.txt"), "w", newline=chr(10)) as f:
        f.write(chr(10).join(lines) + chr(10))
    print("walls_c.jpg, walls_n.jpg:", len(rows), "slots")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
    dungeons(sys.argv[1] if len(sys.argv) > 1 else ".")
    walls(sys.argv[1] if len(sys.argv) > 1 else ".")
