#!/usr/bin/env python3
"""Sets the version of chosen assembly references in a .NET DLL to 0.0.0.0.

RimWar.dll and Outposts.dll change version with every release of their mods. A reference to a newer
version than the installed one can fail to load, so the built DLLs ask for no particular version.
Usage: relax_refs.py file.dll Name [Name...]
"""
import struct
import sys


def main(path, names):
    data = bytearray(open(path, 'rb').read())
    u16 = lambda o: struct.unpack_from('<H', data, o)[0]
    u32 = lambda o: struct.unpack_from('<I', data, o)[0]
    pe = u32(0x3C)
    sections, optional = u16(pe + 6), pe + 24
    directories = optional + (112 if u16(optional) == 0x20B else 96)
    table = [struct.unpack_from('<IIII', data, optional + u16(pe + 20) + 40 * i + 8) for i in range(sections)]

    def offset(rva):
        for vsize, va, rsize, raw in table:
            if va <= rva < va + max(vsize, rsize):
                return rva - va + raw
        raise ValueError(hex(rva))

    meta = offset(u32(offset(u32(directories + 14 * 8)) + 8))
    pos = meta + 16 + u32(meta + 12)
    count, pos, streams = u16(pos + 2), pos + 4, {}
    for _ in range(count):
        start, end = u32(pos), data.index(0, pos + 8)
        name = data[pos + 8:end].decode()
        streams[name] = meta + start
        pos += 8 + (len(name) // 4 + 1) * 4

    tables = streams['#~']
    heaps, valid, pos, rows = data[tables + 6], struct.unpack_from('<Q', data, tables + 8)[0], tables + 24, {}
    for i in range(64):
        if valid >> i & 1:
            rows[i], pos = u32(pos), pos + 4
    s, g, b = (4 if heaps & bit else 2 for bit in (1, 2, 4))
    idx = lambda t: 4 if rows.get(t, 0) > 0xFFFF else 2
    cod = lambda ts, bits: 4 if max(rows.get(t, 0) for t in ts) >= 1 << (16 - bits) else 2
    tdr, mdr, mf = cod((2, 1, 27), 2), cod((6, 10), 1), cod((4, 6), 1)
    attr = cod((6, 4, 1, 2, 8, 9, 10, 0, 14, 23, 20, 17, 26, 27, 32, 35, 38, 39, 40, 42, 44, 43), 5)
    size = {0: 2 + s + 3 * g, 1: cod((0, 26, 35, 1), 2) + 2 * s, 2: 4 + 2 * s + tdr + idx(4) + idx(6), 3: idx(4),
            4: 2 + s + b, 5: idx(6), 6: 8 + s + b + idx(8), 7: idx(8), 8: 4 + s, 9: idx(2) + tdr,
            10: cod((2, 1, 26, 6, 27), 3) + s + b, 11: 2 + cod((4, 8, 23), 2) + b, 12: attr + cod((6, 10), 3) + b,
            13: cod((4, 8), 1) + b, 14: 2 + cod((2, 6, 32), 2) + b, 15: 6 + idx(2), 16: 4 + idx(4), 17: b,
            18: idx(2) + idx(20), 19: idx(20), 20: 2 + s + tdr, 21: idx(2) + idx(23), 22: idx(23), 23: 2 + s + b,
            24: 2 + idx(6) + cod((20, 23), 1), 25: idx(2) + 2 * mdr, 26: s, 27: b, 28: 2 + mf + s + idx(26),
            29: 4 + idx(4), 30: 8, 31: 4, 32: 16 + b + 2 * s, 33: 4, 34: 12, 35: 12 + 2 * b + 2 * s}
    for i in range(35):
        pos += rows.get(i, 0) * size[i]

    changed = []
    for r in range(rows.get(35, 0)):
        o = pos + r * size[35]
        at = streams['#Strings'] + (u32 if s == 4 else u16)(o + 12 + b)
        name, version = data[at:data.index(0, at)].decode(), struct.unpack_from('<4H', data, o)
        print(f'  {name} {".".join(map(str, version))}')
        if name in names:
            struct.pack_into('<4H', data, o, 0, 0, 0, 0)
            changed.append(name)
    open(path, 'wb').write(data)
    print(f'{path}: relaxed {changed}')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2:])
