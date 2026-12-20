"""Generic tile-map renderer for home-made games.

Reads three files for each map: ``map_tiles_<id>``, ``map_blocks_<id>`` and
``map_layout_<id>``. Files may be raw ``.bin`` or the original 9-12 bit LZW
plus ARC RLE90 ``.lzw`` format. The old game-specific names, palettes, and
eight-map limit are intentionally gone.

Examples::

    python hz_maps.py path/to/asm path/to/maps
    python hz_maps.py assets rendered --compression raw --map-size 32x24 \
        --block-size 2x2 --ids meadow,ruins
    python hz_maps.py assets rendered --palette \
        000,222,444,666,888,AAA,CCC,EEE,048,06C,08E,0AE,840,A60,C80,E00

Each output map contains ``map.png``, a ``blocks.png`` catalogue, and the raw
decoded ``layout.bin``/``blocks.bin`` files for downstream editing.
"""

from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path
from typing import Iterable, Sequence

from PIL import Image


DEFAULT_PALETTE = [
    (0, 0, 0), (32, 32, 32), (64, 64, 64), (96, 96, 96),
    (128, 128, 128), (160, 160, 160), (192, 192, 192), (224, 224, 224),
    (32, 64, 96), (48, 96, 128), (64, 128, 160), (96, 160, 192),
    (96, 64, 32), (128, 80, 32), (176, 112, 48), (224, 160, 80),
]


def decode_lzw_rle(data: bytes) -> bytes:
    """Decode the 9-12 bit LZW + ARC RLE90 stream used by the source game."""
    output = bytearray()
    state = {"n_bits": 9, "maxcode": 511, "free_ent": 257,
             "clear": False, "offset": 0, "size": 0, "pos": 0, "buf": b""}
    maxmax = 0x1000
    prefix = [0] * maxmax
    suffix = list(range(256)) + [0] * (maxmax - 256)

    def getcode() -> int:
        if (state["clear"] or state["offset"] >= state["size"] or
                state["free_ent"] > state["maxcode"]):
            if state["free_ent"] > state["maxcode"]:
                state["n_bits"] += 1
                state["maxcode"] = (maxmax if state["n_bits"] == 12
                                     else (1 << state["n_bits"]) - 1)
            if state["clear"]:
                state["n_bits"] = 9
                state["maxcode"] = 511
                state["clear"] = False
            state["buf"] = data[state["pos"]:state["pos"] + state["n_bits"]]
            state["pos"] += len(state["buf"])
            if not state["buf"]:
                return -1
            state["offset"] = 0
            state["size"] = (len(state["buf"]) << 3) - (state["n_bits"] - 1)
        value = 0
        for i in range(state["n_bits"]):
            bit = state["offset"] + i
            if (state["buf"][bit >> 3] >> (bit & 7)) & 1:
                value |= 1 << i
        state["offset"] += state["n_bits"]
        return value

    rle_repeat = False
    last = 0

    def putc(value: int) -> None:
        nonlocal rle_repeat, last
        if rle_repeat:
            rle_repeat = False
            if value == 0:
                output.append(0x90)
                last = 0x90
            else:
                output.extend([last] * (value - 1))
        elif value == 0x90:
            rle_repeat = True
        else:
            output.append(value)
            last = value

    oldcode = getcode()
    if oldcode == -1:
        return bytes(output)
    finchar = oldcode
    putc(finchar)
    while True:
        code = getcode()
        if code == -1:
            break
        if code == 256:
            state["clear"] = True
            state["free_ent"] = 256
            code = getcode()
            if code == -1:
                break
        incode = code
        stack = []
        if code >= state["free_ent"]:
            stack.append(finchar)
            code = oldcode
        while code >= 256:
            stack.append(suffix[code])
            code = prefix[code]
        finchar = suffix[code]
        stack.append(finchar)
        for value in reversed(stack):
            putc(value)
        if state["free_ent"] < maxmax:
            prefix[state["free_ent"]] = oldcode
            suffix[state["free_ent"]] = finchar
            state["free_ent"] += 1
        oldcode = incode
    return bytes(output)


def parse_size(value: str) -> tuple[int, int]:
    match = re.fullmatch(r"(\d+)(?:x|,)(\d+)", value.lower())
    if not match or int(match.group(1)) <= 0 or int(match.group(2)) <= 0:
        raise argparse.ArgumentTypeError("size must look like WIDTHxHEIGHT")
    return int(match.group(1)), int(match.group(2))


def parse_int(value: str) -> int:
    try:
        return int(value, 0)
    except ValueError as exc:
        raise argparse.ArgumentTypeError(f"invalid integer: {value}") from exc


def parse_palette(value: str) -> list[tuple[int, int, int]]:
    """Parse 12-bit words (MD-style RGB) or ordinary #RRGGBB colours."""
    colours = []
    for item in value.replace(";", ",").split(","):
        item = item.strip()
        if not item:
            continue
        if item.startswith("#"):
            if len(item) != 7:
                raise ValueError(f"invalid colour {item!r}")
            colours.append(tuple(int(item[i:i + 2], 16) for i in (1, 3, 5)))
        else:
            word = int(item, 16) if not item.lower().startswith("0x") else int(item, 0)
            colours.append(tuple(((word >> shift) & 0xF) * 17 for shift in (0, 4, 8)))
    if not colours or len(colours) > 16:
        raise ValueError("palette must contain between 1 and 16 colours")
    return colours


def read_palette(args: argparse.Namespace) -> list[tuple[int, int, int]]:
    if args.palette_file:
        return parse_palette(args.palette_file.read_text(encoding="utf-8"))
    return parse_palette(args.palette) if args.palette else DEFAULT_PALETTE


def discover_ids(data_dir: Path) -> list[str]:
    ids = set()
    for path in sorted(data_dir.glob("map_tiles_*.*")):
        if path.suffix in (".lzw", ".bin"):
            ids.add(path.stem[len("map_tiles_"):])
    return sorted(ids)


def load_asset(data_dir: Path, stem: str, compression: str) -> bytes:
    candidates = [data_dir / f"{stem}.lzw", data_dir / f"{stem}.bin"]
    path = next((candidate for candidate in candidates if candidate.exists()), None)
    if path is None:
        raise FileNotFoundError(f"missing {stem}.lzw or {stem}.bin in {data_dir}")
    data = path.read_bytes()
    mode = compression if compression != "auto" else ("lzw" if path.suffix == ".lzw" else "raw")
    return decode_lzw_rle(data) if mode == "lzw" else data


def render_map(tiles: bytes, blocks: bytes, layout: bytes, palette: Sequence[tuple[int, int, int]],
               map_size: tuple[int, int], block_size: tuple[int, int], tile_size: int,
               tile_bpp: int, word_bytes: int, endian: str, tile_mask: int,
               block_mask: int, flip_x_bit: int, flip_y_bit: int,
               out_dir: Path, catalogue_columns: int) -> None:
    map_width, map_height = map_size
    block_width, block_height = block_size
    if tile_bpp not in (4, 8):
        raise ValueError("tile-bpp must be 4 or 8")
    if tile_bpp == 4 and tile_size % 2:
        raise ValueError("4bpp tiles must have an even tile size")
    tile_bytes = tile_size * tile_size * tile_bpp // 8
    if len(tiles) < tile_bytes:
        raise ValueError("tile data is empty or shorter than one tile")

    tile_count = len(tiles) // tile_bytes
    tile_images = []
    for index in range(tile_count):
        raw = tiles[index * tile_bytes:(index + 1) * tile_bytes]
        image = Image.new("RGB", (tile_size, tile_size))
        pixels = image.load()
        for y in range(tile_size):
            for x in range(tile_size):
                if tile_bpp == 4:
                    colour_index = (raw[y * (tile_size // 2) + x // 2] >> (4 if x % 2 == 0 else 0)) & 0xF
                else:
                    colour_index = raw[y * tile_size + x]
                pixels[x, y] = palette[colour_index % len(palette)]
        tile_images.append(image)

    blank = Image.new("RGB", (tile_size, tile_size), (255, 0, 255))

    def tile_image(word: int) -> Image.Image:
        image = tile_images[word & tile_mask] if (word & tile_mask) < tile_count else blank
        if flip_x_bit >= 0 and word & (1 << flip_x_bit):
            image = image.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        if flip_y_bit >= 0 and word & (1 << flip_y_bit):
            image = image.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
        return image

    block_bytes = block_width * block_height * word_bytes
    block_count = len(blocks) // block_bytes
    block_images = []
    for block_index in range(block_count):
        image = Image.new("RGB", (block_width * tile_size, block_height * tile_size))
        for cell in range(block_width * block_height):
            offset = block_index * block_bytes + cell * word_bytes
            word = int.from_bytes(blocks[offset:offset + word_bytes], endian)
            image.paste(tile_image(word), ((cell % block_width) * tile_size,
                                           (cell // block_width) * tile_size))
        block_images.append(image)

    layout_bytes = map_width * map_height * word_bytes
    if len(layout) < layout_bytes:
        raise ValueError(f"layout needs {layout_bytes} bytes, only has {len(layout)}")
    result = Image.new("RGB", (map_width * block_width * tile_size,
                                map_height * block_height * tile_size), (255, 0, 255))
    for row in range(map_height):
        for column in range(map_width):
            offset = (row * map_width + column) * word_bytes
            block_index = int.from_bytes(layout[offset:offset + word_bytes], endian) & block_mask
            if block_index < block_count:
                result.paste(block_images[block_index],
                             (column * block_width * tile_size, row * block_height * tile_size))

    out_dir.mkdir(parents=True, exist_ok=True)
    result.save(out_dir / "map.png")
    columns = max(1, catalogue_columns)
    rows = max(1, (block_count + columns - 1) // columns)
    cell_width = block_width * tile_size + 2
    cell_height = block_height * tile_size + 2
    catalogue = Image.new("RGB", (columns * cell_width, rows * cell_height), (255, 0, 255))
    for index, image in enumerate(block_images):
        catalogue.paste(image, ((index % columns) * cell_width, (index // columns) * cell_height))
    catalogue.resize((catalogue.width * 2, catalogue.height * 2), Image.Resampling.NEAREST).save(out_dir / "blocks.png")
    (out_dir / "layout.bin").write_bytes(layout)
    (out_dir / "blocks.bin").write_bytes(blocks)


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("input_dir", type=Path, help="asset directory, or an asm directory containing packed/")
    parser.add_argument("output_dir", type=Path, help="directory for rendered maps")
    parser.add_argument("--data-dir", type=Path, help="directory containing map_tiles/map_blocks/map_layout files")
    parser.add_argument("--ids", help="comma-separated map IDs; otherwise discover map_tiles_* files")
    parser.add_argument("--compression", choices=("auto", "lzw", "raw"), default="auto")
    parser.add_argument("--map-size", type=parse_size, default=(64, 64), metavar="WIDTHxHEIGHT")
    parser.add_argument("--block-size", type=parse_size, default=(4, 4), metavar="WIDTHxHEIGHT")
    parser.add_argument("--tile-size", type=int, default=8)
    parser.add_argument("--tile-bpp", type=int, choices=(4, 8), default=4)
    parser.add_argument("--word-bytes", type=int, choices=(1, 2, 4), default=2)
    parser.add_argument("--endian", choices=("little", "big"), default="big")
    parser.add_argument("--tile-mask", type=parse_int, default=None,
                        help="tile index mask; defaults to all bits in a word")
    parser.add_argument("--block-mask", type=parse_int, default=None,
                        help="block index mask; defaults to all bits in a word")
    parser.add_argument("--flip-x-bit", type=int, default=-1,
                        help="word bit for horizontal flip; -1 disables flipping")
    parser.add_argument("--flip-y-bit", type=int, default=-1,
                        help="word bit for vertical flip; -1 disables flipping")
    parser.add_argument("--catalogue-columns", type=int, default=16)
    parser.add_argument("--palette", help="comma-separated 12-bit words or #RRGGBB colours")
    parser.add_argument("--palette-file", type=Path, help="text file containing palette values")
    return parser


def main(argv: Iterable[str] | None = None) -> int:
    args = build_parser().parse_args(argv)
    packed = args.input_dir / "packed"
    data_dir = args.data_dir or (packed if packed.is_dir() else args.input_dir)
    ids = [item.strip() for item in args.ids.split(",")] if args.ids else discover_ids(data_dir)
    if not ids:
        raise SystemExit(f"no map_tiles_*.lzw or map_tiles_*.bin files found in {data_dir}")
    try:
        palette = read_palette(args)
        word_mask = (1 << (args.word_bytes * 8)) - 1
        tile_mask = word_mask if args.tile_mask is None else args.tile_mask
        block_mask = word_mask if args.block_mask is None else args.block_mask
        for map_id in ids:
            print(f"{map_id}: ", end="", flush=True)
            tiles = load_asset(data_dir, f"map_tiles_{map_id}", args.compression)
            blocks = load_asset(data_dir, f"map_blocks_{map_id}", args.compression)
            layout = load_asset(data_dir, f"map_layout_{map_id}", args.compression)
            render_map(tiles, blocks, layout, palette, args.map_size, args.block_size,
                       args.tile_size, args.tile_bpp, args.word_bytes, args.endian,
                       tile_mask, block_mask, args.flip_x_bit, args.flip_y_bit,
                       args.output_dir / map_id, args.catalogue_columns)
            print(f"{len(tiles)} tile bytes, {len(blocks)} block bytes, {len(layout)} layout bytes")
    except (OSError, ValueError) as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
