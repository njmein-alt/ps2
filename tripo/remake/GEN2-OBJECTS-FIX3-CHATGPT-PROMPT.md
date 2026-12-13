# Prompt for ChatGPT: third fix round for the Gen 2 objects (detail)

The second round got the camera and shapes right but the objects came out plain, then with a cracked-marble
pattern laid over them. This round asks for real modelled detail, **one object per message**, each with its
own reference pictures. All the pictures are in `C:\Users\njmei\Pictures\gen2_fix3\`.

How to use it:

1. Start a **new** ChatGPT chat. Paste the **opening message** below and attach the two style examples:
   `C:\Users\njmei\Pictures\gen2_fix3\style_example_46_front.png` and
   `C:\Users\njmei\Pictures\gen2_fix3\style_example_41_left.png`.
2. Then for each object send its **object message**, attaching the two pictures it names (the Gen 2
   picture, and your latest front view for the shape).
3. Save the four views as `front.png`, `left.png`, `right.png`, `back.png` in
   `C:\Users\njmei\Documents\Codex\2026-12-08\source-image-c-users-njmei-appdata\Gen2-object-views\NN`,
   replacing the old ones.

Already good, not in this round: 35, 39, 41, 42, 45, 46, 47.

---

## Opening message

```
I am turning game objects into 3D models. For each object I will send you: (1) its original picture from
a 16-bit-era sci-fi RPG remake ("Generation 2" artwork), drawn from above at about 45 degrees, and (2) a
plain side view showing the right SHAPE. You will make four views of it: front, left, right, back.

The two attached images are the STYLE I want for every view: a detailed, high-quality 3D game-asset
render. Look at how they are made:
- Real modelled detail: bevelled edges on every plate, recessed panel seams, raised panels, bolts and
  rivets, grilles with depth, pipes with flanges and clamps, small glowing lights.
- Materials that read clearly: painted or brushed metal with soft highlights along edges, a little dirt
  in the corners and light scratches on edges. Stone looks like carved stone blocks.
- Colour taken from the original picture.

Do NOT do these (they happened last time):
- No plain smooth blocks with no detail.
- No texture or pattern laid over the surface: no marble veins, no cracks, no smudges, no white patches,
  no "concrete" or "stone" pattern on metal.
- Do not copy the original picture's overhead angle: every view is a true side view, camera level with
  the middle of the object, looking straight at it. The top shows only as a thin edge.

Every view: plain pure white background, no floor, no shadow, soft even light, long lens (no
perspective), whole object centred with about 8% margin, base on the same line in all four views,
square 2048 x 2048, all four the same scale. Left view: the object's front faces image-left. Right
view: the front faces image-right.

Reply "ready" and I will send the first object.
```

## Object messages

Each one: attach `C:\Users\njmei\Pictures\gen2_fix3\NN_gen2.png` (the Gen 2 picture) and
`...\Gen2-object-views\NN\front.png` (your latest front: the shape to keep).

```
Object 7: pale-blue engine block, 3 x 3 m, 2 m tall. Keep the shape of the attached front view (a squat
block of stacked horizontal fins). Detail from the Gen 2 picture: the fins are thick, curved armour
plates in pale blue-teal painted metal, overlapping like scales and sloping down, each with a darker
groove along it and worn, slightly rusty brown edges. Between the fins at the corners, dark gaps. Low on
the front, a dark recessed vent grille with two small yellow lights either side. A thick dark-steel
frame along the bottom. On top (just showing over the top edge in side views): six round dark ports
with raised rims. Four views.
```

```
Object 8: grey spaceship standing upright on its tail, 4 x 4 m, 5 m tall. Keep the shape of the attached
front view. Detail from the Gen 2 picture: a light grey / off-white hull made of many layered armour
plates with recessed seams; a long central spine with a row of small dark rectangular slots and vents;
the nose cone in stacked segments; two big engine pods low on either side with ribbed casings and dark
exhaust nozzles pointing down; swept fins with panel lines and darker edges. Machined, slightly worn
metal, no texture pattern. Four views.
```

```
Object 15: beige stone pillar, 2 x 2 m, 3 m tall, EIGHT-SIDED. From the front you see the middle face
straight on and two angled faces either side getting narrower. Detail from the Gen 2 picture: carved
sandstone in stacked bands; each band has a deep chevron (V) carved into every face, with crisp edges
and darker shadow in the cut; thin darker joints between the bands; a small dark rectangular slot in the
front, about halfway up; edges a little chipped. Plain flat top. Four views.
```

```
Object 17: narrow grey stone pillar, 1 x 1 m, 3 m tall. Keep the attached shape (square shaft of stacked
blocks, short pyramid cap). Detail from the Gen 2 picture: grey-green carved stone blocks with bevelled
edges, deep joints between them, a few small square notches cut into the block corners, slightly
weathered. No cracks pattern. Four views.
```

```
Object 23: big grey machine block, 3 x 3 m, 1.5 m tall. Your earlier LEFT, RIGHT and BACK views were
right (attach them too: Gen2-object-views\23\left.png, right.png, back.png). Make a new FRONT in exactly
that style and detail: the same thick bevelled olive-grey metal walls with a row of panels and a plinth,
a vent grille or two, and the machinery (drum rows, red lights) just showing over the top edge. Then
check the other three still match it. Four views.
```

```
Object 25: pink-and-steel round column, 2 x 2 m, 4 m tall. Keep the attached shape (a round column on a
wide low stepped round base). Detail from the Gen 2 picture: the column is salmon-pink painted metal in
curved panels with vertical seams; brushed steel bands round it at intervals, each band held by U-shaped
steel clamps with bolts; near the foot a ring of chunky steel brackets. The base: stepped brushed-steel
rings with radial bracket ribs and small vent slots round the bottom. Plain flat cap. Four views.
```

```
Object 27: grey computer cabinet, 1 m wide, 2 m deep, 2.5 m tall. Keep the attached shape (narrow
front, stepped long sides). Detail from the Gen 2 picture: dark grey metal casing with bevelled edges and
recessed panels; on the front, inset panels in steps, a vent strip, and a small glowing green light
near the bottom; on the long sides, rows of recessed panels and a couple of vent grilles; the top edge
shows a light grey grid (the top surface). No marble, no cracks. Four views.
```

```
Object 28: steel column, 2 x 2 m, 4 m tall. Keep the attached shape (round column, wide low stepped base,
flat cap). Detail from the Gen 2 picture: brushed light-steel column with vertical panel seams and
raised bands; near its foot a ring of open curved brackets (like ribs) joining it to the base; the base
is stepped steel rings with ribbed vent slots all round. Clean even metal: no white patches, no marble.
Four views.
```

```
Object 32: twin green glass capsules, 4 x 2 m, 2.5 m tall. Keep the attached layout. Detail from the
Gen 2 picture: each capsule is a ROUND glass cylinder (curved glass with highlights) full of glowing
green liquid with a dark creature shape floating inside; thick steel rings top and bottom with bolts,
and blue-grey hoses clipped to the bottom ring; each stands on a round stepped steel base. Between them
a short steel pipe and a small console with a red and a blue indicator light. Four views.
```

```
Object 33: large steel generator, 4 x 4 m, 2 m tall. Keep the attached shape (a low square housing).
Detail from the Gen 2 picture: a thick bevelled steel frame round the housing; the walls in recessed
panels with bolts; on the left and right walls, the round ends of the big drums inside show as raised
discs along the top; on the front and back, the end of the central spine with a small red light in the
middle of the top edge and a vent grille below it; a dark plinth along the bottom. Four views.
```

```
Object 36: twin upright steel pipes in a frame, 2 x 2 m, 2.5 m tall. Keep the attached shape. Detail
from the Gen 2 picture: pale grey-green painted metal pipes with flange rings and bolts at each joint;
a round valve wheel on each pipe; at top and bottom the pipes bend into chunky OCTAGONAL dark-steel
collars bolted to the frame; the frame is thick bevelled steel beams. No marble. Four views.
```

```
Object 37: the same column as 28, the column itself dark rust-red painted metal with brushed-steel bands
and clamps, the base steel. Same detail as 28. 2 x 2 m, 4 m tall. Four views.
```

```
Object 38: the same column as 28, all brushed steel, plus a half-round hatch door in the front of the
base (a recessed arched door with a frame and bolts). Same detail as 28, no white patches. 2 x 2 m,
4 m tall. Four views.
```

```
Object 43: tall capsule column, 1.5 x 1.5 m, 5 m tall. Keep the attached shape. Detail from the Gen 2
picture: two round glass windows of glowing green liquid, each with a dark creature shape inside, one
above the other; thick bolted steel rings above and below each window; a big round steel collar
between them with a recessed ring; a stepped steel base with hoses clipped on. Four views.
```

```
Object 44: steel pipe junction, 3 x 3 m, 1.5 m tall. Your earlier LEFT and RIGHT views were right
(attach them too: Gen2-object-views\44\left.png, right.png). Make a new FRONT and BACK in exactly that
style: a squat round steel core with bolted plates, a red light glowing on its top rim, two pipe arms
going out left and right along the floor with flanged elbows, and two short upright pipes with collars
behind the core. Four views.
```
