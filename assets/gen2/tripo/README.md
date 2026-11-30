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
- Left, right and back: Tripo's multiview from that front (Tripo's image tool refused back views of her). The back was checked against `BTLDAT/0213`; its hair is a little fuller than the battle figure's.

## Models

Each figure folder has `model.glb`: the Tripo multiview model (HD v3.1, ~1M triangles, 8K PBR textures, lighting removed), made from that folder's four views after Tripo upscaled them. It is Tripo's raw output with meshopt compression (`EXT_meshopt_compression`); most engines read it directly, and `npx @gltf-transform/cli copy model.glb plain.glb` decompresses it for Blender. No matte pass (it dulled the anime look).

- `party/01_rolf/model.glb`: Tripo model 01a22a92-aa8f-7a9c-8710-ad7521840b9b
- `party/02_nei/model.glb`: Tripo model 01a22caa-0376-78d3-816f-8d076000c872
