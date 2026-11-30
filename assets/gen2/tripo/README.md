# Tripo views from generation:2 art

Four-view inputs for Tripo multiview models, made from the gen2 art in this folder's siblings.
One folder per figure: `front.png`, `left.png` (figure faces image-left), `right.png`, `back.png`, all 1015×1015 on white.

## party/01_rolf

- Front: Tripo Studio *Generate Image* (Nano Banana 2) from `EVENT/0034` + `EVENT/0035` stacked into one full figure, plus a face close-up, with a face-faithful anime prompt.
- Back: same tool from the front render + `BTLDAT/0212` (Rolf's battle figure seen from behind): shoulder-blade plates, three red diamonds down the spine strip, headband round the back, H buckle.
- Left: same tool from the front and back renders, pure side profile.
- Right: the left view mirrored (Rolf's outfit is symmetrical).

## party/02_nei

- Head (face, hair, ears) from the original game portrait `assets/portraits/party/p-n-portrait.png`; body and outfit from gen2 `EVENT/0036` + `EVENT/0037`. Front made with Tripo Studio *Generate Image*, ears then shortened by an edit ("keep the steep upward angle, only move the tips down").
- Then redrawn in an A-pose (arms ~45 degrees out, hands clear of the thighs) so she rigs cleanly; the first model had a hand fused to her thigh.
- Left, right and back: Tripo's multiview from the A-pose front (Tripo's image tool refused back views of her). The back was checked against `BTLDAT/0213`; its hair is a little fuller than the battle figure's.

## party/03_rudo

- Front: Tripo Studio *Generate Image* from `EVENT/0038` + `EVENT/0039` and a face close-up, drawn in an A-pose.
- Back: same tool from the front + `BTLDAT/0214` (back plate with two red lights and a grille).
- Left and right: generated separately (his outfit is not symmetrical: the red chest plate is on his left).

## party/04_amy

- Front: Tripo Studio *Generate Image* from `EVENT/0040` + `EVENT/0041` and a face close-up, drawn in an A-pose.
- Back: same tool from the front + `BTLDAT/0215` (poncho with tassel fringe seen from behind).
- Left: same tool from the front and back renders. Right: the left view mirrored (her outfit is symmetrical).

## party/05_hugh

- Front: Tripo Studio *Generate Image* from `EVENT/0042` + `EVENT/0043` and a face close-up, drawn in an A-pose.
- Back: same tool from the front + `BTLDAT/0216` (scarf tail hanging down his back, darker yoke across the shoulders).
- Left and right: generated separately (his outfit is not symmetrical: crest badge on his left chest, scarf front end on his right).

## party/06_anna

- Front: Tripo Studio *Generate Image* from `EVENT/0044` + `EVENT/0045` and a face close-up, drawn in an A-pose.
- Back: same tool from the front + `BTLDAT/0217` (long wavy hair down her back).
- Left: same tool, with the skirt slit on her left side. Right: a slit-free side render mirrored (Tripo kept drawing her facing left).

## party/07_kain

- Front: Tripo Studio *Generate Image* from `EVENT/0046` + `EVENT/0047` and a face close-up, drawn in an A-pose.
- Back: same tool from the front + `BTLDAT/0218` (spiky hair, black collar strap, seam lines across the back). The quilted knee pads also show on the backs of the knees.
- Left and right: generated separately (the name patch is on his right chest, the dark badge on his left).

## party/08_shir

- Front: Tripo Studio *Generate Image* from `EVENT/0048` + `EVENT/0049` and a face close-up, drawn in an A-pose with legs uncrossed.
- Back: same tool from the front + `BTLDAT/0219` (square sailor-collar flap, red pouch on her left hip).
- Left and right: generated separately (the pouch is only on her left hip).

## Models

Each figure folder has `model.glb`: the Tripo multiview model (HD v3.1, ~1M triangles, 8K PBR textures, lighting removed), made from that folder's four views after Tripo upscaled them. It is Tripo's raw output with meshopt compression (`EXT_meshopt_compression`); most engines read it directly, and `npx @gltf-transform/cli copy model.glb plain.glb` decompresses it for Blender. No matte pass (it dulled the anime look).

- `party/01_rolf/model.glb`: Tripo model 01a22a92-aa8f-7a9c-8710-ad7521840b9b
- `party/02_nei/model.glb`: Tripo model 01a22d51-7efc-792c-81fd-e852e887d74c (A-pose)
- `party/03_rudo/model.glb`: Tripo model 01a22db4-930d-7859-973b-205edc9aa0b3 (A-pose)
- `party/04_amy/model.glb`: Tripo model 01a22dce-a510-79a5-ac52-bc19985c90c1 (A-pose)
- `party/05_hugh/model.glb`: Tripo model 01a22dd5-f85d-7f1e-b7a0-30cabebdd81f (A-pose)
- `party/06_anna/model.glb`: Tripo model 01a22ddb-866e-714a-a419-636ff37910b4 (A-pose)
- `party/07_kain/model.glb`: Tripo model 01a22ddf-4ab2-7d9e-940c-a3cba745210b (A-pose)
- `party/08_shir/model.glb`: Tripo model 01a22de3-4ccc-7634-a27e-a6df04bfff75 (A-pose)

## Rigs and animations

Each figure folder also has `rigged.glb` (Tripo auto-rig, Unity-style humanoid skeleton, 67 bones; set the Animation Type to Humanoid in Unity) and `anim/` with Tripo preset clips (`walk.glb`, `slash.glb`). Clips are skeleton-only and play on `rigged.glb`.

- Rolf: rigged model 01a22cc6-73f0-75af-b256-8b9f1cc58215
- Nei: rigged model 01a22d53-d50c-7815-91c4-2e591d9f8f46 (her slash clip ends with the left hand pushed into the hip: a clip-fit issue, fix in Unity with arm spacing or IK)
- Rudo: rigged model 01a22db7-15d0-7d5d-bbdf-56e476ac1da9
- Amy: rigged model 01a22dd5-4a5a-79fa-9081-edb7ef10c73e (her poncho is one piece with the body, so it bends with the torso; add bones or cloth in Unity for a looser poncho. In the deepest slash frame her fists touch the skirt hem.)
- Hugh: rigged model 01a22ddd-57ff-7824-9288-3f5c3bb42c54 (the scarf's back tail is weighted to the body, so it swings as a stiff flap and passes between the legs; give it its own bones or cloth in Unity)
- Anna: rigged model 01a22de0-9bb0-7928-aae4-c7be8c9c72c1 (her long hair moves as one mass with the head and falls over her face at the deepest slash bend; add hair bones in Unity for loose hair)
- Kain: rigged model 01a22de2-e852-7421-970b-79209c578a5a (clean: gloves and hands keep their shape in both clips)
- Shir: rigged model 01a22de7-76af-7d6e-8317-3da002ab19e1 (clean: hands stay clear of the skirt and pouch in both clips)
