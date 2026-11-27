"""gen_battle_anims.py - battle animation tables from ps2.asm, for the battle screen.

    python -I ps2cs/tools/gen_battle_anims.py <repo> <path to ps2.asm>

Writes unity/Assets/PhantasyStar2/BattleAnims.cs:
  - the animation scripts (asm: AnimBattleCharacter, AnimEnemyIdle/Act/Attack/UseSkill/Skill,
    AnimWeapon, AnimTechnique). One byte per tick: 1..$7F = mapping frame v-1, 0 = hidden,
    $FF = end/loop, $FE = delete, $FD = hit, others = commands (see Ps2BattleView);
  - EnemyXPosArray (formation layout -> x of each enemy, absolute: screen = x - $80);
  - for each weapon (item - KNIFE) and technique: the effect sheet and animation of the cast or
    swing, and of the hit on the target (WeaponProperties, TechniqueProperties);
  - for each effect sheet: where each frame sits relative to its object (the middle of its
    sprite pieces). The repo's effect PNGs crop every frame to itself, losing that.
"""
import os
import re
import sys

sys.dont_write_bytecode = True

repo, asm_path = sys.argv[1], sys.argv[2]
L = open(asm_path, encoding="latin-1").read().split("\n")
idx = {}
for i, l in enumerate(L):
    m = re.match(r"^([A-Za-z_]\w*):", l)
    if m:
        idx.setdefault(m.group(1), i)


def num(v):
    v = v.strip()
    return int(v[1:], 16) if v.startswith("$") else int(v)


def data(label):
    """The dc.b bytes after a label (stops at the next label or other directive)."""
    out = []
    for l in L[idx[label] + 1:]:
        st = l.split(";")[0].strip()
        if re.match(r"^[A-Za-z_]\w*:", l):
            break
        if not st or st == "even":
            continue
        m = re.match(r"dc\.b\s+(.*)", st)
        if not m:
            break
        out += [num(v) for v in m.group(1).split(",")]
    return out


def table(label):
    """The labels a 'dc.w X-label' offset table points at, in order."""
    out = []
    for l in L[idx[label] + 1:]:
        m = re.match(r"\s*dc\.w\s+(\w+)-" + label + r"\b", l)
        if not m:
            if l.strip() == "" or l.strip().startswith(";"):
                continue
            break
        out.append(m.group(1))
    return out


def scripts(label):
    return [data(t) for t in table(label)]


# ---- effect sheets: mapping label -> repo PNG -------------------------------------------
SHEETS = {
    "Map_WeaponKnife": "w-knife", "Map_WeaponSword": "w-sword", "Map_WpnLaserSwd": "w-laser-sword",
    "Map_WpnLacSword": "w-laconian-sword", "Map_WeaponBar": "w-steel-bar", "Map_WpnLaserBar": "w-laser-bar",
    "Map_WpnFireStaff": "w-fire-staff", "Map_WpnBowGun": "w-bowgun", "Map_TsuAndLaserShot": "w-laser-shot-and-tsu",
    "Map_WeaponPulse": "w-pulse-cannon", "Map_WpnIenShotFired": "w-n-shot-fired",
    "Map_MegidAndIenShotAttack": "w-n-shot-hit-and-megid", "Map_WpnSlasherThrown": "w-slasher-thrown",
    "Map_WpnSlasherAttack": "w-slasher-hit", "Map_FanbiAcidShot": "e-attacks-fanbite-acid-shot",
    "Map_TechFoi": "t-foi", "Map_TechGraCast": "t-gra-cast", "Map_TechGraAttack": "t-gra-hit",
    "Map_TechZanCast": "t-zan-cast", "Map_TechZanAttack": "t-zan-hit", "Map_TechTsuCast": "t-tsu-cast",
    "Map_TechGajCast": "t-gaj-cast", "Map_TechGajAttack": "t-gaj-hit", "Map_TechShiftCast": "t-shift-cast",
    "Map_TechShiftAttack": "t-shift-hit", "Map_TechSakCast": "t-sak-cast", "Map_TechDebanAttack": "t-deban-hit",
    "Map_TechMegidCast": "t-megid-cast", "Map_TechGen": "t-gen", "Map_TechEijiaAttack": "t-eijia-hit",
    # the same two sheets under the names this revision of the disassembly uses
    "Map_WpnNeiShotFired": "w-n-shot-fired", "Map_MegidAndNeiShotAttack": "w-n-shot-hit-and-megid",
}


def frame_boxes(label):
    """Per mapping frame: (empty, cx, cy) - the middle of its sprite pieces, in pixels from the
    object's position. Pieces: y, size, attr, tile, x (signed y and x; size = (w-1)<<2 | (h-1))."""
    frames = table(label) or [label]
    out = []
    for f in frames:
        d = data(f) if f in idx else []
        if not d or d[0] == 0 or d[0] & 0x80:
            out.append((True, 0, 0))
            continue
        x0 = y0 = 10 ** 6
        x1 = y1 = -10 ** 6
        for k in range(d[0]):
            p = d[1 + k * 5: 6 + k * 5]
            if len(p) < 5:
                break
            y, sz, _, _, x = p
            y = y - 256 if y > 127 else y
            x = x - 256 if x > 127 else x
            w, h = ((sz >> 2) & 3) + 1, (sz & 3) + 1
            x0, y0, x1, y1 = min(x0, x), min(y0, y), max(x1, x + w * 8), max(y1, y + h * 8)
        out.append((False, (x0 + x1) / 2, (y0 + y1) / 2))
    return out


def props(prefix, first_label, skip):
    """Weapon/technique property records in order: (cast mapping, hit anim, hit mapping)."""
    labels = [l for l in sorted(idx, key=idx.get) if l.startswith(prefix) and idx[l] >= idx[first_label]]
    out = []
    for lab in labels:
        longs = []
        for l in L[idx[lab] + 1: idx[lab] + 8]:
            m = re.match(r"\s*dc\.l\s+(.*)", l.split(";")[0])
            if m:
                longs.append(m.group(1).strip())
            if len(longs) == 2:
                break

        def parse(v):
            hi, mp = 0, None
            for part in v.split("|"):
                part = part.strip()
                if part.startswith("$"):
                    hi = (int(part[1:], 16) >> 24) & 0xFF
                elif part != "0":
                    mp = part
            return hi, mp
        (_, cast_map), (hit_hi, hit_map) = parse(longs[0]), parse(longs[1])
        out.append((lab[len(prefix):], cast_map, hit_hi & 0x7F, hit_map))
    return out


weapons = props("WeaponProp_", "WeaponProp_Knife", 4)
techs = props("TechProp_", "TechProp_Foi", 2)

# EnemyXPosArray: 10 rows of 5 words
xs = []
for l in L[idx["EnemyXPosArray"] + 1:]:
    m = re.match(r"\s*dc\.w\s+(.*)", l.split(";")[0])
    if not m:
        break
    xs.append([num(v) for v in m.group(1).split(",")])


def cs_bytes(rows):
    return "\n".join("            new byte[] { " + ", ".join("0x%02X" % b for b in r) + " }," for r in rows)


used_maps = sorted({m for _, c, _, h in weapons + techs for m in (c, h) if m})
missing = [m for m in used_maps if m not in SHEETS]
if missing:
    print("no sheet for", missing)

out = []
out.append("// BattleAnims.cs - battle animation tables (asm: AnimBattleCharacter, AnimEnemy*, AnimWeapon,")
out.append("// AnimTechnique, EnemyXPosArray, WeaponProperties, TechniqueProperties).")
out.append("// Generated by ps2cs/tools/gen_battle_anims.py from ps2.asm - do not edit by hand.")
out.append("namespace PhantasyStar2")
out.append("{")
out.append("    public static class BattleAnims")
out.append("    {")
for name, label in [("Character", "AnimBattleCharacter"), ("EnemyIdle", "AnimEnemyIdle"), ("EnemyAct", "AnimEnemyAct"),
                    ("EnemyAttack", "AnimEnemyAttack"), ("EnemyUseSkill", "AnimEnemyUseSkill"),
                    ("EnemySkill", "AnimEnemySkill"), ("Weapon", "AnimWeapon"), ("Technique", "AnimTechnique")]:
    rows = scripts(label)
    out.append(f"        public static readonly byte[][] {name} = {{   // {label}, {len(rows)} scripts")
    out.append(cs_bytes(rows))
    out.append("        };")
    out.append("")
out.append("        /// <summary>EnemyXPosArray[formation layout][n]: absolute x (screen x = value - 0x80).</summary>")
out.append("        public static readonly short[][] EnemyX = {")
out.append("\n".join("            new short[] { " + ", ".join("0x%X" % v for v in r) + " }," for r in xs))
out.append("        };")
out.append("")


def sheet_of(mp):
    return '"%s"' % SHEETS[mp] if mp in SHEETS else "null"


out.append("        public struct Fx { public string castSheet, hitSheet; public int hitAnim; }")
out.append("")
out.append("        /// <summary>Per weapon (item - ITEM_KNIFE): the swing's sheet (played with Weapon[index]) and")
out.append("        /// the hit's sheet and Weapon[] script (WeaponProperties).</summary>")
out.append("        public static readonly Fx[] WeaponFx = {")
for name, c, h, hm in weapons:
    out.append(f"            new Fx {{ castSheet = {sheet_of(c)}, hitSheet = {sheet_of(hm)}, hitAnim = 0x{h:02X} }},   // {name}")
out.append("        };")
out.append("")
out.append("        /// <summary>Per technique: TechFx[id - 1] (asm: TechniqueProperties-$A), the cast's sheet (played with Technique[id]) and the hit's sheet")
out.append("        /// and Weapon[] script (TechniqueProperties).</summary>")
out.append("        public static readonly Fx[] TechFx = {")
for name, c, h, hm in techs:
    out.append(f"            new Fx {{ castSheet = {sheet_of(c)}, hitSheet = {sheet_of(hm)}, hitAnim = 0x{h:02X} }},   // {name}")
out.append("        };")
out.append("")
out.append("        /// <summary>Each effect sheet's frames: the middle of the frame's sprite pieces, relative to the")
out.append("        /// object, or (int.MinValue) for a frame with nothing in it (left out of the PNG).</summary>")
out.append("        public static readonly System.Collections.Generic.Dictionary<string, int[]> FrameMiddles =")
out.append("            new System.Collections.Generic.Dictionary<string, int[]>")
out.append("        {")
for mp, png in sorted(SHEETS.items(), key=lambda kv: kv[1]):
    if mp not in idx:
        continue
    vals = []
    for empty, cx, cy in frame_boxes(mp):
        vals += ["int.MinValue", "0"] if empty else [str(int(cx)), str(int(cy))]
    out.append(f'            ["{png}"] = new int[] {{ {", ".join(vals)} }},')
out.append("        };")
out.append("    }")
out.append("}")
dst = os.path.join(repo, "unity", "Assets", "PhantasyStar2", "BattleAnims.cs")
open(dst, "w", encoding="utf-8", newline="\n").write("\n".join(out) + "\n")
print(f"{len(weapons)} weapons, {len(techs)} techniques, {len(xs)} layouts -> {dst}")
