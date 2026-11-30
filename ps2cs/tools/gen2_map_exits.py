"""gen2_map_exits.py - where generation:2's map exits lead, from the table in the game program
(SLPM_625.53 offset 0x14be60, one record a map: the layers' tilesets, then the exits as
triples (0x270F0000 + trigger id, flags, target map), ended by 65535; see assets/gen2/HANDOFF.md
and tools/gen2_maps.py, which assigns the records to maps the same way).

Writes assets/gen2/maps/exits.json: {map: {trigger id: [target map, arrival trigger, facing]}}.

    python ps2cs/tools/gen2_map_exits.py MAPDATA.DAT SLPM_625.53
"""
import json
import os
import struct
import sys

sys.dont_write_bytecode = True
repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
sys.path.insert(0, os.path.join(repo, 'tools'))
import gen2_maps as G      # noqa: E402


def main():
    ents = G.archive(sys.argv[1])
    maps = [i for i, d in enumerate(ents) if G.is_map(d)]
    exe = open(sys.argv[2], 'rb').read()
    start = 0x14be60
    words = struct.unpack_from('<%di' % ((0x14f600 - start) // 4), exe, start)
    records, cur = [], []
    for w in words:
        cur.append(w)
        if w == 65535:
            records.append(cur)
            cur = []

    def slots(m):
        count = struct.unpack_from('<I', ents[m], 0)[0]
        return [ents[m][32 + 16 * k] for k in range(count)]
    found, prev = {}, 0
    for r in records:
        i = 0
        while i < len(r) and r[i] == 0:
            i += 1
        j = i
        while j < len(r) and 70 <= r[j] <= 340:
            j += 1
        layers = r[i:j]
        if not layers:
            continue

        def fits(m):
            s = slots(m)
            return len(s) == len(layers) and all(layers[x] == layers[y] for x in range(len(layers))
                                                  for y in range(len(layers)) if s[x] == s[y])
        cands = [m for m in maps if m not in found and fits(m)]
        pick = ([m for m in cands if m > prev] or cands or [None])[0]
        if pick is not None:
            found[pick] = r
            prev = pick
    # trigger id -> [target map, the trigger one arrives at there, the way one faces]
    out = {str(m): {str(r[k] & 0xFFFF): [r[k + 2], r[k + 1] & 0xFFFF, r[k + 1] >> 16]
                    for k in range(len(r) - 2) if r[k] >> 16 == 0x270F}
           for m, r in sorted(found.items())}
    path = os.path.join(repo, 'assets', 'gen2', 'maps', 'exits.json')
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(out, f, separators=(',', ':'))
    print(len(out), 'maps')


if __name__ == '__main__':
    main()
