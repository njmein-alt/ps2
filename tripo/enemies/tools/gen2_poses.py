"""Standing pose of each gen2 enemy from the game's Ps2Gen2 sheets -> g2e/<letter>.png (RGBA)."""
import io, subprocess
from PIL import Image
GIT = ["git", "-C", "C:/Users/njmei/Documents/ps2-fresh"]
P = "origin/main:unity/Assets/PhantasyStar2/Resources/Ps2Gen2/"
IDS = dict(f=1, a=2, p=3, m=4, w=5, s=6, s2=7, v=8, w2=9, b=10, b2=11, i=12, p2=13, s3=14, s4=15, h=16, c=17,
           s5=18, f2=19, t=20, s6=21, c2=22, m2=23, h2=24, w3=25, i2=26, t2=27, l=28, l2=29, f3=30, a2=31,
           j=32, s7=33, p3=34, p4=35)
txt = subprocess.run(GIT + ["show", P + "enemies.txt"], capture_output=True, text=True).stdout.split("\n")
poses, stand = {}, {}
for ln in txt:
    t = ln.split()
    if not t: continue
    if t[0] == "pose": poses[(int(t[1]), int(t[2]))] = tuple(map(int, t[3:9]))
    if t[0] == "anim" and t[2] == "0" and int(t[1]) not in stand: stand[int(t[1])] = int(t[3].split(":")[0])
for k, n in IDS.items():
    raw = subprocess.run(GIT + ["show", P + f"enemy_{n}.png.bytes"], capture_output=True).stdout
    sheet = Image.open(io.BytesIO(raw)).convert("RGBA")
    x, y, w, h, dx, dy = poses[(n, stand.get(n, 0))]
    sheet.crop((x, y, x + w, y + h)).save(f"g2e/{k}.png")
print("ok", len(IDS))
