"""Read-only helpers for TaleWorlds.Native.dll: PE sections, .pdata function bounds, capstone sweep.

Needs capstone (the PyGhidra venv has it, or `pip install capstone`):
  python natlib.py dis 0x5D29E3 [length-hex]
An Image also builds from bytes (`Image.from_bytes`), so tests run on small synthetic PE images.
Nothing here writes to the game folder.
"""
import bisect
import hashlib
import os
import struct
import sys

import capstone

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402

# The installed engine file: under $BANNERLORD_GAME_DIR when it is set, else under the tools' default install root.
DEFAULT_DLL = os.path.join(game_dir(DEFAULT_GAME_ROOT), "bin", "Win64_Shipping_Client", "TaleWorlds.Native.dll")


class Image:
    def __init__(self, path=DEFAULT_DLL, data=None):
        self.path = path
        if data is None:
            with open(path, "rb") as f:
                data = f.read()
        self.d = data
        d = self.d
        self.sha256 = hashlib.sha256(d).hexdigest()
        e = struct.unpack_from("<I", d, 0x3C)[0]
        coff = e + 4
        nsec = struct.unpack_from("<H", d, coff + 2)[0]
        self.timestamp = struct.unpack_from("<I", d, coff + 4)[0]
        opt = struct.unpack_from("<H", d, coff + 16)[0]
        self.image_base = struct.unpack_from("<Q", d, coff + 20 + 24)[0]
        self.size_of_image = struct.unpack_from("<I", d, coff + 20 + 56)[0]
        so = coff + 20 + opt
        self.secs = {}
        for i in range(nsec):
            n = d[so + i * 40: so + i * 40 + 8].rstrip(b"\0").decode()
            vs, va, rs, ro = struct.unpack_from("<IIII", d, so + i * 40 + 8)
            self.secs[n] = (va, vs, ro, rs)
        va, vs, ro, rs = self.secs[".pdata"]
        ents = []
        for i in range(0, vs - 11, 12):
            s, en, u = struct.unpack_from("<III", d, ro + i)
            if s:
                ents.append((s, en, u))
        ents.sort()
        self.funcs = ents
        self.starts = [e[0] for e in ents]
        self.md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
        self.mdd = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
        self.mdd.detail = True

    @classmethod
    def from_bytes(cls, data):
        return cls(path="<bytes>", data=bytes(data))

    def off(self, rva):
        for va, vs, ro, rs in self.secs.values():
            if va <= rva < va + max(vs, rs):
                return ro + rva - va
        return None

    def read(self, rva, n):
        o = self.off(rva)
        return self.d[o:o + n]

    def sec_of(self, rva):
        for n, (va, vs, ro, rs) in self.secs.items():
            if va <= rva < va + max(vs, rs):
                return n
        return None

    def pdata_of(self, rva):
        i = bisect.bisect_right(self.starts, rva) - 1
        if i >= 0 and self.funcs[i][0] <= rva < self.funcs[i][1]:
            return self.funcs[i]
        return None

    def primary_start(self, rva):
        """Follow chained unwind info back to the primary function start."""
        f = self.pdata_of(rva)
        seen = 0
        while f and seen < 16:
            u = f[2]
            uo = self.off(u)
            if uo is None:
                return f[0]
            flags = self.d[uo] >> 3
            if not flags & 4:  # UNW_FLAG_CHAININFO
                return f[0]
            cnt = self.d[uo + 2]
            co = uo + 4 + ((cnt + 1) & ~1) * 2
            s, e, uu = struct.unpack_from("<III", self.d, co)
            f = (s, e, uu)
            seen += 1
        return f[0] if f else None

    def func_key(self, rva):
        """Primary function start; for code without pdata, the start of its gap between pdata ranges."""
        k = self.primary_start(rva)
        if k:
            return k
        if not hasattr(self, "_gaps"):
            self._gaps = [s for s, e, inp in self.code_ranges() if not inp]
        i = bisect.bisect_right(self._gaps, rva) - 1
        return self._gaps[i] if i >= 0 else rva

    def code_ranges(self):
        """pdata ranges plus the gaps between them (leaf functions have no pdata)."""
        va, vs, ro, rs = self.secs[".text"]
        end = va + vs
        cur = va
        out = []
        for s, e, u in self.funcs:
            if s > cur:
                out.append((cur, s, False))
            if e > cur:
                out.append((max(s, cur), e, True))
                cur = e
        if cur < end:
            out.append((cur, end, False))
        return out

    def sweep(self):
        """Yield (addr, size, mnemonic, op_str) over all of .text. Gaps restart after undecodable bytes."""
        for s, e, inp in self.code_ranges():
            o = self.off(s)
            pos = s
            while pos < e:
                last = pos
                for a, sz, m, op in self.md.disasm_lite(self.d[o + pos - s:o + e - s], pos):
                    yield a, sz, m, op
                    last = a + sz
                if last >= e:
                    break
                pos = last + 1  # skip one undecodable byte

    def dis(self, start, end):
        o = self.off(start)
        return list(self.md.disasm_lite(self.d[o:o + end - start], start))


def main():
    img = Image()
    cmd = sys.argv[1]
    if cmd == "dis":
        rva = int(sys.argv[2], 16)
        f = img.pdata_of(rva)
        s, e = (f[0], f[1]) if f else (rva, rva + 0x100)
        if len(sys.argv) > 3:
            s, e = rva, rva + int(sys.argv[3], 16)
        print(f"; function {s:#x}..{e:#x} primary {img.primary_start(s) or 0:#x}")
        for a, sz, m, op in img.dis(s, e):
            print(f"{a:#09x} {img.read(a, sz).hex():<24} {m} {op}")


if __name__ == "__main__":
    main()
