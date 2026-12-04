# Ground textures

High-quality, seamless, top-down versions of the 12 most common flat ground
blocks from the original Phantasy Star II maps. `t_` = town blocks, `o_` =
overworld blocks. Each PNG is 1254 x 1254 and tiles in both directions.

| File | Original block |
|---|---|
| t_grass | town grass |
| t_drygrass | town dry grass / dirt |
| t_paving | grey herringbone paving |
| t_ruinpaving | broken paving with weeds |
| t_snow | snow |
| t_walkway | blue striped walkway / bridge |
| t_river | town river |
| o_grass | overworld grass |
| o_grassdirt | overworld grass with dirt |
| o_desert | desert |
| o_sea | sea |
| o_deepwater | deep water |

Made by the owner (stylized set, 2026-12-03). The snow and broken-paving tiles
had faint edge seams; these were removed by cross-fading the tile's last rows
and columns into its first ones (14-48 px) and resizing back to 1254 px.

## Depth maps

Each texture has `<name>_height.png` (greyscale, white = high) and
`<name>_normal.png` (OpenGL / Unity convention, green = +Y), made for free from
the colour image by `make_depth_maps.py` (multi-scale band-pass of brightness;
all filters wrap, so the maps tile seamlessly like the textures). Water tiles
get a weak normal strength; paving, walkway and desert a strong one.
Rebuild: `python make_depth_maps.py <dir>` with the PNGs in `<dir>/tex/g`.
