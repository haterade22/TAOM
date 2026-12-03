#!/usr/bin/env python3
"""Unit tests for tools/native_agent_capacity (the site generator for the native agent capacity patch).

Run:  python -m unittest tools.tests.test_native_agent_capacity

The rule tests run on small synthetic PE images built here from hand-assembled instruction bytes, with the
v1.5.7 layout numbers as the fixture. They need capstone (skipped without it) and no Ghidra, no game and no
cached engine-method map. The opt-in test on the installed TaleWorlds.Native.dll (TAOM_NATIVE_AGENT_IT=1) also
needs the engine-method map `tools/native_decompile.py` caches (or TAOM_ENGINE_METHODS); it skips when any is absent.
"""
import json
import os
import struct
import sys
import tempfile
import unittest
import unittest.mock

HERE = os.path.dirname(os.path.abspath(__file__))
TOOL_DIR = os.path.join(os.path.dirname(HERE), "native_agent_capacity")
sys.path.insert(0, TOOL_DIR)

try:
    import capstone  # noqa: F401
    HAVE_CAPSTONE = True
except ImportError:
    HAVE_CAPSTONE = False

if HAVE_CAPSTONE:
    import mission_layout as ML
    import mission_sites as MS
    import emit_resource as ER
    from natlib import Image, DEFAULT_DLL

# The v1.5.7 layout (TaleWorlds.Native.dll 27df81f6a94555be), as mission_layout.derive prints it.
LAYOUT = {
    "capacity": 2040, "capacity_rva": 0x1900, "alloc_rva": 0x1B00, "allocator": 0x717430,
    "mission_size": 0x1184B40, "mission_ctor": 0x1000,
    "pool": {"ctor": 0x5C50A0, "stride": 3168, "table": 6462720, "counter": 6466800, "size": 6466816},
    "pool_a": 11600, "pool_b": 6478416,
    "rec": {"base": 12945232, "stride": 560, "table": 14087632, "counter": 14091712},
    "cont": {"ctor": 0x5C55C0, "stride": 712, "table": 1452480, "counter": 1456560, "size": 1456568,
             "c1": 14091720, "c2": 15548288},
    "tail": 17004856,
}
NEW_8160 = {"pool_size": 25867216, "pool_b": 25878816, "rec": 51746032, "c1": 56331960, "c2": 62158208,
            "tail": 67984456, "mission_size": 69348944}

TEXT, RDATA, PDATA = 0x1000, 0x3000, 0x4000
RET = b"\xC3"


def le(v, n=4):
    return v.to_bytes(n, "little")


def build_image(funcs, rdata=None):
    """A tiny PE: .text at 0x1000 (functions at the given RVAs, int3 between), .rdata at 0x3000, .pdata at 0x4000.
    The file offset of every section equals its RVA. funcs: {rva: code bytes}."""
    f = bytearray(0x5000)
    f[0x3C:0x40] = le(0x80)
    f[0x80:0x84] = b"PE\0\0"
    coff = 0x84
    f[coff + 2:coff + 4] = le(4, 2)
    f[coff + 4:coff + 8] = le(0x6AF2FF4C)
    f[coff + 16:coff + 18] = le(0xF0, 2)
    f[coff + 20 + 24:coff + 20 + 32] = le(0x180000000, 8)
    f[coff + 20 + 56:coff + 20 + 60] = le(0x5000)
    so = coff + 20 + 0xF0
    pd = sorted(funcs)
    # a large, empty .data so the image is as big as the engine's: RVAs below its end are image-relative candidates
    f[so + 3 * 40:so + 3 * 40 + 8] = b".data".ljust(8, b"\0")
    f[so + 3 * 40 + 8:so + 3 * 40 + 24] = struct.pack("<IIII", 0x700000, 0x10000, 0, 0)
    for i, (name, va, vs) in enumerate([(b".text", TEXT, 0x2000 - 0x1000), (b".rdata", RDATA, 0x1000),
                                         (b".pdata", PDATA, 12 * len(pd))]):
        o = so + i * 40
        f[o:o + 8] = name.ljust(8, b"\0")
        f[o + 8:o + 24] = struct.pack("<IIII", vs, va, vs, va)
    for i in range(TEXT, TEXT + 0x1000):
        f[i] = 0xCC
    for k, rva in enumerate(pd):
        code = funcs[rva]
        f[rva:rva + len(code)] = code
        f[PDATA + 12 * k:PDATA + 12 * k + 12] = struct.pack("<III", rva, rva + len(code), 0)
    rdata = struct.pack("<iii", -1, 2046, 11) if rdata is None else rdata  # a compression row, as the engine has one
    f[RDATA:RDATA + len(rdata)] = rdata
    return Image.from_bytes(bytes(f))


# instruction bytes (checked against capstone in the tests below)
CMP_EAX_POOLA_COUNTER = bytes.fromhex("3b8144da6200")          # cmp eax, [rcx + 0x62da44]
MOV_EAX_TAIL = bytes.fromhex("8b81384a1801")                    # mov eax, [rcx + 0x1184a38]
MOV_EAX_TAIL_RDX = bytes.fromhex("8b82384a1801")                # mov eax, [rdx + 0x1184a38]
MOV_ESI_CAP = bytes.fromhex("bef8070000")                       # mov esi, 0x7f8
MOV_EAX_UNCONFIRMED = bytes.fromhex("8b8200390401")             # mov eax, [rdx + 0x1043900]
LEA_RAX_IMAGE_BASE_AT_1400 = bytes.fromhex("488d05f9ebffff")    # lea rax, [rip - 0x1407]
MOV_ECX_IDX_CONFIRMED = bytes.fromhex("8b8c9044da6200")         # mov ecx, [rax + rdx*4 + 0x62da44]
MOV_EDX_IDX_UNCONFIRMED = bytes.fromhex("8b94885" "0ca6200")    # mov edx, [rax + rcx*4 + 0x62ca50]
MOV_EAX_SLOT_INTERIOR = bytes.fromhex("8b81e0088100")           # mov eax, [rcx + 0x8108e0]
INC_POOL_COUNTER = bytes.fromhex("ff81f0ac6200")                # inc dword [rcx + 0x62acf0]
GET_MAX_AGENTS = bytes.fromhex("b8f8070000c3")                  # mov eax, 0x7f8; ret
MOV_EDX_8C = bytes.fromhex("bac03f0000")                       # mov edx, 0x3fc0 (8 x 2040)
MOV_ECX_800 = bytes.fromhex("b900080000")                      # mov ecx, 0x800
TEST_FLAG_800 = bytes.fromhex("f7412400080000")                # test dword ptr [rcx + 0x24], 0x800
# mov edx, 0xcc; top: add rcx, 0x7bc0; sub edx, 1; jne top; ret
LOOP_X10 = bytes.fromhex("bacc000000" "4881c1c07b0000" "83ea01" "75f4") + RET
ADD_FOLDED = bytes.fromhex("4881c7217f2000" "498d3cff") + RET  # add rdi, 0x207f21; lea rdi, [r15 + rdi*8]


def lea_rip(at, target):
    return bytes.fromhex("488d05") + struct.pack("<i", target - (at + 7))


def synthetic():
    funcs = {
        0x1000: CMP_EAX_POOLA_COUNTER + MOV_EAX_TAIL + RET,                      # the constructor seed
        0x1100: MOV_EAX_TAIL_RDX + MOV_ESI_CAP + RET,                            # confirmed by value; a count
        0x1200: MOV_EAX_UNCONFIRMED + RET,                                       # a Mission field nothing confirms
        0x1300: MOV_ESI_CAP + RET,                                               # a count in unrelated code
        0x1400: LEA_RAX_IMAGE_BASE_AT_1400 + MOV_ECX_IDX_CONFIRMED + MOV_EDX_IDX_UNCONFIRMED + RET,
        0x1500: MOV_EAX_SLOT_INTERIOR + RET,                                     # inside a slot array
        0x1600: LOOP_X10,
        0x1700: ADD_FOLDED,
        0x1800: lea_rip(0x1800, RDATA) + RET,                                    # reads the compression row
        0x1900: GET_MAX_AGENTS,
        0x1A00: INC_POOL_COUNTER + RET,                                          # a pool's own counter
    }
    rdata = struct.pack("<iii", -1, 2046, 11)
    return build_image(funcs, rdata)


def analyse(img, n, dec=None):
    return MS.analyse(img, LAYOUT, n, dec or {}, [])


def finish(img, n, dec=None):
    """The synthetic images carry one compression row and no user of it, so it is decided patch unless dec says more."""
    img, L, fr, new, raw, dropped, dec, rel, conf_v, out, review = analyse(img, n, {RDATA: "patch", **(dec or {})})
    rows, tabs = MS.finish(img, L, fr, new, raw, dropped, dec, rel, conf_v, out, review, n)
    return MS.finalize(rows), review, dropped, conf_v, rel


@unittest.skipUnless(HAVE_CAPSTONE, "capstone is not installed")
class SegmentTests(unittest.TestCase):
    D = 4080 - 2040

    def test_segments_slope_per_segment_matches_the_plan_table(self):
        slopes = {0x62CA50: 3168, 0x62DA40: 3170, 0x62DA50: 3170, 0xC58750: 6340, 0xD6F5D0: 6900,
                  0xD705C0: 6902, 0xD705C8: 6902, 0xED2F88: 7614, 0xED3F78: 7616, 0xED3F80: 7616,
                  0x1037938: 8330}
        for old, slope in slopes.items():
            new, name = ML.remap(LAYOUT, 4080, "mission", old)
            self.assertEqual(slope * self.D, new - old, f"{old:#x} in {name}")

    def test_pool_a_slots_never_move(self):
        self.assertEqual((0x2D50, "poolA.slots"), ML.remap(LAYOUT, 8160, "mission", 0x2D50))

    def test_sub_object_frames_use_their_own_table_and_counter_slopes(self):
        cases = [("pool", 0x629D00, 3168), ("pool", 0x62ACF0, 3170), ("pool", 0x62ACF4, 3170),
                 ("cont", 0x1629C0, 712), ("cont", 0x1639B0, 714), ("recs", 0x116E80, 560),
                 ("recs", 0x117E70, 562)]
        for frame, old, slope in cases:
            new, _ = ML.remap(LAYOUT, 4080, frame, old)
            self.assertEqual(slope * self.D, new - old, f"{frame} {old:#x}")

    def test_identity_at_vanilla_capacity_for_every_segment_start(self):
        fr, new = ML.segments(LAYOUT, 2040)
        for a, b, nb, name in fr["mission"]:
            self.assertEqual(a, nb, name)
        self.assertEqual(LAYOUT["mission_size"], new["mission_size"])

    def test_new_layout_at_8160_matches_the_plan(self):
        _, new = ML.segments(LAYOUT, 8160)
        self.assertEqual(NEW_8160, new)

    def test_capacity_not_a_multiple_of_8_is_refused(self):
        with self.assertRaises(ValueError):
            ML.segments(LAYOUT, 2044)

    def test_offset_outside_every_segment_is_not_moved(self):
        self.assertEqual((None, None), ML.remap(LAYOUT, 4080, "mission", 0x100))


@unittest.skipUnless(HAVE_CAPSTONE, "capstone is not installed")
class ImageTests(unittest.TestCase):
    def test_encodings_decode_as_documented(self):
        cases = [(CMP_EAX_POOLA_COUNTER, "cmp eax, dword ptr [rcx + 0x62da44]"),
                 (MOV_EAX_TAIL, "mov eax, dword ptr [rcx + 0x1184a38]"),
                 (MOV_ESI_CAP, "mov esi, 0x7f8"),
                 (MOV_ECX_IDX_CONFIRMED, "mov ecx, dword ptr [rax + rdx*4 + 0x62da44]"),
                 (MOV_EDX_IDX_UNCONFIRMED, "mov edx, dword ptr [rax + rcx*4 + 0x62ca50]"),
                 (INC_POOL_COUNTER, "inc dword ptr [rcx + 0x62acf0]"),
                 (ADD_FOLDED[:7], "add rdi, 0x207f21"), (ADD_FOLDED[7:11], "lea rdi, [r15 + rdi*8]")]
        md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
        for code, text in cases:
            ins = list(md.disasm(code, 0x1000))
            self.assertEqual(1, len(ins), code.hex())
            self.assertEqual(text, f"{ins[0].mnemonic} {ins[0].op_str}")

    def test_from_bytes_reads_header_sections_and_pdata(self):
        img = synthetic()
        self.assertEqual(0x6AF2FF4C, img.timestamp)
        self.assertEqual(0x5000, img.size_of_image)
        self.assertEqual({".text", ".rdata", ".pdata", ".data"}, set(img.secs))
        self.assertEqual(0x1100, img.pdata_of(0x1105)[0])
        self.assertIsNone(img.pdata_of(0x1180))
        self.assertEqual(MOV_ESI_CAP, img.read(0x1106, 5))


@unittest.skipUnless(HAVE_CAPSTONE, "capstone is not installed")
class RuleTests(unittest.TestCase):
    """One test per rule of mission_sites.py, each on a small synthetic image."""

    def setUp(self):
        self.img = synthetic()

    def old_values(self, rows, group=None):
        return {(r["rva"], r["old"]) for r in rows if group is None or r["group"] == group}

    def test_mission_field_in_the_tail_is_a_displacement_site_with_the_new_offset(self):
        rows, *_ = finish(self.img, 4080)
        site = next(r for r in rows if r["rva"] == 0x1006 and r["old"] == 0x1184A38)
        self.assertEqual(("field displacement", "tail", 2), (site["group"], site["segment"], site["field_off"]))
        self.assertEqual(0x1184A38 + 8330 * 2040, site["new"])
        self.assertEqual(le(site["new"]).hex(), site["new_bytes"])

    def test_pool_counter_field_moves_by_the_counter_slope(self):
        rows, *_ = finish(self.img, 4080)
        site = next(r for r in rows if r["rva"] == 0x1000)
        self.assertEqual(0x62DA44 + 3170 * 2040, site["new"])

    def test_field_confirmed_through_a_confirmed_function_is_patched(self):
        _, review, _, conf_v, rel = finish(self.img, 4080)
        self.assertIn(0x1184A38, conf_v)
        self.assertIn(0x1100, rel)

    def test_unconfirmed_mission_field_goes_to_review_and_is_not_patched(self):
        rows, review, *_ = finish(self.img, 4080)
        self.assertIn((0x1200 + 2, 0x1043900), {(s["rva"] + 2, s["old"]) for w, s in review
                                                 if w == "unconfirmed Mission field"})
        self.assertNotIn(0x1043900, {r["old"] for r in rows})

    def test_unconfirmed_field_with_a_patch_decision_is_patched(self):
        rows, review, *_ = finish(self.img, 4080, {0x1200: "patch"})
        self.assertIn(0x1043900, {r["old"] for r in rows})
        self.assertEqual([], [s for w, s in review if w == "unconfirmed Mission field"])

    def test_image_relative_access_is_dropped_unless_its_value_is_a_confirmed_field(self):
        rows, review, dropped, *_ = finish(self.img, 4080)
        olds = {(r["rva"], r["old"]) for r in rows}
        self.assertIn((0x1407, 0x62DA44), olds)           # rescued: the value is a confirmed field
        self.assertNotIn(0x62CA50, {r["old"] for r in rows})
        self.assertEqual(1, dropped["image-relative mission"])

    def test_access_deep_inside_a_slot_array_is_not_a_field(self):
        rows, _, dropped, *_ = finish(self.img, 4080)
        self.assertNotIn(0x8108E0, {r["old"] for r in rows})
        self.assertEqual(1, dropped["interior slot (not a Mission field)"])

    def test_pool_counter_inside_a_pool_function_is_a_sub_object_site(self):
        rows, *_ = finish(self.img, 4080)
        site = next(r for r in rows if r["rva"] == 0x1A00)
        self.assertEqual("sub-object tail (pool)", site["group"])
        self.assertEqual(0x62ACF0 + 3170 * 2040, site["new"])

    def test_capacity_constant_in_a_mission_function_becomes_n(self):
        rows, *_ = finish(self.img, 4080)
        site = next(r for r in rows if r["rva"] == 0x1100 + 6)
        self.assertEqual(("capacity count", 4080), (site["group"], site["new"]))

    def test_capacity_constant_in_an_unrelated_function_goes_to_review(self):
        rows, review, *_ = finish(self.img, 4080)
        self.assertIn(("capacity-like constant in an unrelated function", 0x1300),
                      [(w, s["func"]) for w, s in review])
        self.assertNotIn(0x1300, {r["func"] for r in rows})

    def test_patch_decision_makes_an_unrelated_count_a_site(self):
        rows, review, *_ = finish(self.img, 4080, {0x1300: "patch"})
        self.assertEqual("capacity count", next(r["group"] for r in rows if r["func"] == 0x1300))
        self.assertEqual([], [s for w, s in review if s["func"] == 0x1300])

    def size_image(self, code):
        """The synthetic image plus one Mission function (it reads a confirmed tail field) holding `code`."""
        funcs = {0x1000: CMP_EAX_POOLA_COUNTER + MOV_EAX_TAIL + RET, 0x1900: GET_MAX_AGENTS,
                 0x1C00: MOV_EAX_TAIL_RDX + code + RET}
        return build_image(funcs)

    def test_8c_buffer_size_in_a_mission_function_needs_a_decision(self):
        rows, review, *_ = finish(self.size_image(MOV_EDX_8C), 4080)
        self.assertIn(("size constant in a Mission function (decide patch or keep)", 0x1C06),
                      [(w, s["rva"]) for w, s in review])
        self.assertNotIn(0x1C06, {r["rva"] for r in rows})

    def test_8c_buffer_size_decided_patch_grows_to_8n(self):
        rows, review, *_ = finish(self.size_image(MOV_EDX_8C), 4080, {0x1C06: "patch"})
        site = next(r for r in rows if r["rva"] == 0x1C06)
        self.assertEqual(("agent buffer size (x8)", 8 * 4080), (site["group"], site["new"]))
        self.assertEqual({"op": "count", "delta": 0, "scale": 8}, ER.site_op(site))
        self.assertEqual(8 * 20400, ER.evaluate(dict(ER.site_op(site), rva=0x1C06), LAYOUT, 20400))

    def test_8c_buffer_size_decided_keep_is_neither_patched_nor_reviewed(self):
        rows, review, *_ = finish(self.size_image(MOV_EDX_8C), 4080, {0x1C06: "keep"})
        self.assertNotIn(0x1C06, {r["rva"] for r in rows} | {s["rva"] for w, s in review})

    def test_flag_test_of_0x800_in_a_mission_function_is_dropped(self):
        rows, review, dropped, *_ = finish(self.size_image(TEST_FLAG_800), 4080)
        self.assertEqual(1, dropped["flag test or mask in Mission code"])
        self.assertNotIn(0x1C06, {r["rva"] for r in rows} | {s["rva"] for w, s in review})

    def test_0x800_moved_into_a_register_in_a_mission_function_needs_a_decision(self):
        _, review, *_ = finish(self.size_image(MOV_ECX_800), 4080)
        self.assertIn(0x1C06, {s["rva"] for w, s in review})

    def test_patch_decision_on_0x800_is_refused(self):
        with self.assertRaises(SystemExit):
            finish(self.size_image(MOV_ECX_800), 4080, {0x1C06: "patch"})

    def test_patch_decision_on_a_size_outside_mission_code_is_refused(self):
        img = build_image({0x1000: CMP_EAX_POOLA_COUNTER + MOV_EAX_TAIL + RET, 0x1900: GET_MAX_AGENTS,
                           0x1C00: MOV_EDX_8C + RET})
        with self.assertRaises(SystemExit):
            finish(img, 4080, {0x1C00: "patch"})

    def test_unrolled_loop_count_divides_n_by_the_unroll_factor(self):
        found = MS.loop_counters(self.img, LAYOUT, {0x1600})
        self.assertEqual([(0x1600, 0xCC, 10)], [(f["rva"], f["old"], f["k"]) for f in found])

    def test_unrolled_loop_row_in_a_mission_function_holds_n_over_k(self):
        funcs = {0x1000: CMP_EAX_POOLA_COUNTER + RET, 0x1600: LOOP_X10[:-1] + MOV_EAX_TAIL + RET, 0x1900: GET_MAX_AGENTS}
        rows, *_ = finish(build_image(funcs), 4080)
        site = next(r for r in rows if r["group"] == "unrolled loop count (x10)")
        self.assertEqual((0xCC, 408), (site["old"], site["new"]))
        self.assertEqual(le(408).hex(), site["new_bytes"])

    def test_unrolled_loop_without_a_stride_step_is_not_a_loop_counter(self):
        code = bytes.fromhex("bacc000000" "4881c1c1000000" "83ea01" "75f4") + RET
        img = build_image({0x1600: code})
        self.assertEqual([], MS.loop_counters(img, LAYOUT, {0x1600}))

    def test_unrolled_count_candidate_without_a_loop_is_counted_as_dropped(self):
        funcs = {0x1000: CMP_EAX_POOLA_COUNTER + RET, 0x1600: bytes.fromhex("bacc000000") + RET, 0x1900: GET_MAX_AGENTS}
        _, _, dropped, _, _ = finish(build_image(funcs), 4080)
        self.assertEqual(1, dropped["unrolled-count candidate not matched as a loop counter"])

    def test_unrolled_count_candidate_claimed_by_a_loop_is_not_counted_as_dropped(self):
        funcs = {0x1000: CMP_EAX_POOLA_COUNTER + RET, 0x1600: LOOP_X10[:-1] + MOV_EAX_TAIL + RET, 0x1900: GET_MAX_AGENTS}
        _, _, dropped, _, _ = finish(build_image(funcs), 4080)
        self.assertEqual(0, dropped["unrolled-count candidate not matched as a loop counter"])

    def test_offset_folded_into_a_scaled_index_is_rewritten_in_index_units(self):
        fr, _ = ML.segments(LAYOUT, 4080)
        rows = MS.scaled_index_sites(self.img, LAYOUT, fr)
        self.assertEqual(1, len(rows))
        self.assertEqual("field offset folded into a x8 index", rows[0]["group"])
        self.assertEqual(0x207F21, rows[0]["old"])
        self.assertEqual((0x103F908 + 8330 * 2040) // 8, rows[0]["new"])

    def test_add_without_a_scaled_index_use_is_not_a_folded_offset(self):
        img = build_image({0x1700: bytes.fromhex("4881c7217f2000") + RET})
        fr, _ = ML.segments(LAYOUT, 4080)
        self.assertEqual([], MS.scaled_index_sites(img, LAYOUT, fr))

    def test_compression_row_gets_the_bit_length_of_n(self):
        rows, *_ = finish(self.img, 8160)
        fields = {r["field_off"]: r for r in rows if r["group"] == "agent id compression"}
        self.assertEqual((RDATA, 8190), (fields[4]["rva"], fields[4]["new"]))
        self.assertEqual(13, fields[8]["new"])
        self.assertEqual(struct.pack("<iii", -1, 2046, 11).hex(), fields[4]["bytes"])

    def test_compression_row_is_identity_at_vanilla_capacity(self):
        rows, *_ = finish(self.img, 2040)
        fields = [r for r in rows if r["group"] == "agent id compression"]
        self.assertEqual([r["old"] for r in fields], [r["new"] for r in fields])

    def table(self, rva, users):
        return {"rva": rva, "min": -1, "max": 2046, "bits": 11, "users": [], "mission_users": users}

    def test_compression_choice_takes_the_one_table_with_the_most_mission_users(self):
        tabs = [self.table(0x3000, 0), self.table(0x3010, 3), self.table(0x3020, 1)]
        self.assertEqual(0x3010, MS.choose_compression_table(tabs, {})["rva"])

    def test_compression_choice_refuses_when_there_is_no_table(self):
        with self.assertRaises(SystemExit):
            MS.choose_compression_table([], {})

    def test_compression_choice_refuses_when_the_top_table_has_no_mission_user(self):
        with self.assertRaises(SystemExit):
            MS.choose_compression_table([self.table(0x3000, 0), self.table(0x3010, 0)], {})

    def test_compression_choice_refuses_a_tie(self):
        with self.assertRaises(SystemExit):
            MS.choose_compression_table([self.table(0x3000, 2), self.table(0x3010, 2)], {})

    def test_compression_choice_ignores_a_table_decided_keep_when_it_would_tie(self):
        tabs = [self.table(0x3000, 2), self.table(0x3010, 2)]
        self.assertEqual(0x3010, MS.choose_compression_table(tabs, {0x3000: "keep"})["rva"])

    def test_compression_choice_refuses_when_every_table_is_decided_keep(self):
        with self.assertRaises(SystemExit):
            MS.choose_compression_table([self.table(0x3000, 2)], {0x3000: "keep"})

    def test_compression_choice_honours_a_patch_decision_over_the_user_count(self):
        tabs = [self.table(0x3000, 5), self.table(0x3010, 0)]
        self.assertEqual(0x3010, MS.choose_compression_table(tabs, {0x3010: "patch"})["rva"])

    def test_compression_choice_refuses_two_patch_decisions(self):
        tabs = [self.table(0x3000, 5), self.table(0x3010, 0)]
        with self.assertRaises(SystemExit):
            MS.choose_compression_table(tabs, {0x3000: "patch", 0x3010: "patch"})

    def test_finish_refuses_an_image_whose_compression_row_has_no_mission_user(self):
        funcs = {0x1000: CMP_EAX_POOLA_COUNTER + MOV_EAX_TAIL + RET, 0x1900: GET_MAX_AGENTS}
        parts = analyse(build_image(funcs), 4080)
        with self.assertRaises(SystemExit):
            MS.finish(*parts, 4080)

    def test_decisions_file_accepts_patch_and_keep(self):
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "decisions.json")
            with open(path, "w", encoding="utf-8") as f:
                json.dump({"_readme": "x", "abcd": {"0x10": "patch", "0x20": "keep"}}, f)
            self.assertEqual({0x10: "patch", 0x20: "keep"}, MS.load_decisions(path, "abcd"))

    def test_decisions_file_with_another_value_is_refused(self):
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "decisions.json")
            with open(path, "w", encoding="utf-8") as f:
                json.dump({"abcd": {"0x10": "patch", "0x20": "kepp"}}, f)
            with self.assertRaises(SystemExit) as ctx:
                MS.load_decisions(path, "abcd")
            self.assertIn("0x20", str(ctx.exception))

    def test_decisions_file_value_is_checked_for_every_build_not_only_the_one_asked(self):
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "decisions.json")
            with open(path, "w", encoding="utf-8") as f:
                json.dump({"abcd": {"0x10": "patch"}, "ef01": {"0x20": True}}, f)
            with self.assertRaises(SystemExit):
                MS.load_decisions(path, "abcd")

    def test_missing_decisions_file_is_refused(self):
        with self.assertRaises(SystemExit):
            MS.load_decisions(os.path.join(TOOL_DIR, "no-such-decisions.json"), "abcd")

    def test_shipped_decisions_file_holds_only_patch_and_keep(self):
        MS.load_decisions(os.path.join(TOOL_DIR, "decisions.json"), "27df81f6a94555be")

    def test_functions_that_read_the_compression_row_are_in_the_patched_ranges(self):
        rows, *_ = finish(self.img, 4080)
        ranges = MS.patched_ranges(self.img, rows)
        self.assertTrue(any(s <= 0x1800 < e for s, e in ranges), "the reader of the .rdata row at 0x1800")

    def test_get_maximum_number_of_agents_becomes_n(self):
        rows, *_ = finish(self.img, 4080)
        site = next(r for r in rows if r["group"] == "GetMaximumNumberOfAgents")
        self.assertEqual((0x1900, 1, 4080), (site["rva"], site["field_off"], site["new"]))

    def test_every_row_is_identity_at_vanilla_capacity(self):
        rows, *_ = finish(self.img, 2040)
        self.assertGreater(len(rows), 8)
        self.assertEqual([], [r for r in rows if r["new"] != r["old"]])

    def test_finalize_rejects_a_field_the_new_value_does_not_fit(self):
        row = {"rva": 0x1000, "field_off": 1, "field_size": 1, "old": 0x7F, "new": 0x1000, "kind": "imm",
               "bytes": "b07fc3"}
        with self.assertRaises(SystemExit):
            MS.finalize([row])

    def test_finalize_rejects_bytes_that_do_not_hold_the_old_value(self):
        row = {"rva": 0x1000, "field_off": 1, "field_size": 4, "old": 0x7F8, "new": 0x7F9, "kind": "imm",
               "bytes": "b801000000c3"}
        with self.assertRaises(SystemExit):
            MS.finalize([row])

    def test_finalize_keeps_one_row_per_site_and_adds_field_bytes(self):
        row = {"rva": 0x1000, "field_off": 1, "field_size": 4, "old": 0x7F8, "new": 0x7F9, "kind": "imm",
               "bytes": "b8f8070000c3"}
        out = MS.finalize([dict(row), dict(row)])
        self.assertEqual(1, len(out))
        self.assertEqual(("f8070000", "f9070000"), (out[0]["old_bytes"], out[0]["new_bytes"]))


@unittest.skipUnless(HAVE_CAPSTONE, "capstone is not installed")
class MethodsPathTests(unittest.TestCase):
    def test_env_override_wins_over_the_default_folder(self):
        old = os.environ.get("TAOM_ENGINE_METHODS")
        os.environ["TAOM_ENGINE_METHODS"] = "x.json"
        try:
            self.assertEqual("x.json", ML.methods_path("abc"))
        finally:
            if old is None:
                del os.environ["TAOM_ENGINE_METHODS"]
            else:
                os.environ["TAOM_ENGINE_METHODS"] = old

    def test_default_name_carries_the_dll_key(self):
        with unittest.mock.patch.dict(os.environ):
            os.environ.pop("TAOM_ENGINE_METHODS", None)
            self.assertEqual(os.path.join("D", "Win64_Shipping_Client-abc.engine-methods.json"),
                             ML.methods_path("abc", "D"))


RESOURCE = os.path.join(os.path.dirname(os.path.dirname(HERE)), "Main", "_Module", "ModuleData", "agent_capacity",
                        "native_agent_sites.json")


def layout_of(entry):
    """The layout dict mission_layout.segments wants, rebuilt from a resource entry."""
    return {"capacity": entry["vanillaCapacity"], "mission_size": entry["missionSize"], "pool_a": entry["poolA"],
            "pool_b": entry["poolB"], "tail": entry["tail"], "pool": entry["pool"], "rec": entry["rec"],
            "cont": entry["cont"]}


@unittest.skipUnless(HAVE_CAPSTONE, "capstone is not installed")
class ResourceOpTests(unittest.TestCase):
    def row(self, group, **kw):
        r = {"rva": 0x1000, "field_off": 1, "field_size": 4, "kind": "imm", "bytes": "b8f8070000c3", "old": 2040,
             "group": group, "frame": "count:C"}
        r.update(kw)
        return r

    def test_op_per_group(self):
        cases = [("allocation size", {"op": "alloc"}),
                 ("field displacement", {"op": "remap", "frame": "mission", "scale": 1}),
                 ("field displacement (add imm)", {"op": "remap", "frame": "mission", "scale": 1}),
                 ("sub-object tail (cont)", {"op": "remap", "frame": "cont", "scale": 1}),
                 ("field offset folded into a x8 index", {"op": "remap", "frame": "mission", "scale": 8}),
                 ("capacity count", {"op": "count", "delta": 0}),
                 ("GetMaximumNumberOfAgents", {"op": "count", "delta": 0}),
                 ("terminal link (C+1)", {"op": "count", "delta": 1}),
                 ("last index (C-1)", {"op": "count", "delta": -1}),
                 ("unrolled loop count (x10)", {"op": "div", "k": 10})]
        for group, op in cases:
            self.assertEqual(op, ER.site_op(self.row(group, frame=group[-5:-1])), group)

    def test_compression_ops_read_min_and_bits_from_the_row(self):
        raw = struct.pack("<iii", -1, 2046, 11).hex()
        mx = ER.site_op(self.row("agent id compression", bytes=raw, field_off=4))
        bits = ER.site_op(self.row("agent id compression", bytes=raw, field_off=8))
        self.assertEqual(({"op": "compMax", "min": -1, "bits": 11}, {"op": "compBits", "min": -1, "bits": 11}),
                         (mx, bits))

    def test_unknown_group_is_refused(self):
        with self.assertRaises(ValueError):
            ER.site_op(self.row("something new"))

    def test_evaluate_each_op(self):
        s = {"rva": 1, "old": 0x1184A38}
        self.assertEqual(0x1184A38 + 8330 * 2040, ER.evaluate(dict(s, op="remap", frame="mission"), LAYOUT, 4080))
        self.assertEqual(NEW_8160["mission_size"], ER.evaluate({"op": "alloc"}, LAYOUT, 8160))
        self.assertEqual(4081, ER.evaluate({"op": "count", "delta": 1}, LAYOUT, 4080))
        self.assertEqual(408, ER.evaluate({"op": "div", "k": 10}, LAYOUT, 4080))
        comp = {"min": -1, "bits": 11}
        self.assertEqual((8190, 13), (ER.evaluate(dict(comp, op="compMax"), LAYOUT, 8160),
                                      ER.evaluate(dict(comp, op="compBits"), LAYOUT, 8160)))
        self.assertEqual((2046, 11), (ER.evaluate(dict(comp, op="compMax"), LAYOUT, 2040),
                                      ER.evaluate(dict(comp, op="compBits"), LAYOUT, 2040)))

    def test_evaluate_folded_index_divides_by_the_scale(self):
        s = {"rva": 1, "old": 0x207F21, "op": "remap", "frame": "mission", "scale": 8}
        self.assertEqual((0x103F908 + 8330 * 2040) // 8, ER.evaluate(s, LAYOUT, 4080))

    def test_evaluate_refuses_a_count_that_the_unrolled_loop_cannot_divide(self):
        with self.assertRaises(ValueError):
            ER.evaluate({"op": "div", "k": 10}, LAYOUT, 4084)

    def test_evaluate_refuses_an_offset_outside_every_segment(self):
        with self.assertRaises(ValueError):
            ER.evaluate({"rva": 1, "old": 0x100, "op": "remap", "frame": "mission"}, LAYOUT, 4080)

    def test_verify_entry_catches_a_wrong_op(self):
        site = {"rva": 0x1000, "off": 1, "w": 4, "b": "b8f8070000c3", "old": 2040, "op": "count", "delta": 1}
        entry = {"sites": [site]}
        row = {"rva": 0x1000, "field_off": 1, "bytes": "b8f8070000c3", "old": 2040, "new": 4080}
        with self.assertRaises(SystemExit):
            ER.verify_entry(entry, LAYOUT, {4080: [row]})
        site["delta"] = 0
        ER.verify_entry(entry, LAYOUT, {4080: [row]})

    def test_check_capacities_include_every_offered_capacity(self):
        self.assertEqual({2040, 4080, 6120, 8160, 12240, 16320, 20400}, set(ER.CHECK_CAPACITIES))

    def test_golden_files_have_a_header_then_rva_offset_and_new_bytes_with_lf_endings(self):
        class Img:
            sha256 = "27df81f6a94555bed79d9bd9a61bf523b64066e5fdb0dd9ac69d9eded20bbc26"

        rows = [{"rva": 5615505, "field_off": 2, "new_bytes": "38e00a03"}, {"rva": 5615518, "field_off": 2, "new_bytes": "e0df0a03"}]
        with tempfile.TemporaryDirectory() as d:
            ER.write_goldens(os.path.join(d, "sub"), Img, {6120: rows})
            with open(os.path.join(d, "sub", "generator-sites-6120.txt"), "rb") as f:
                data = f.read()
        self.assertNotIn(b"\r", data)
        lines = data.decode("ascii").split("\n")
        self.assertEqual("", lines.pop())
        self.assertEqual("# rva off new_field_bytes: tools/native_agent_capacity/mission_sites.py output, "
                         "TaleWorlds.Native.dll 27df81f6a94555be, capacity 6120", lines[0])
        self.assertEqual(["5615505 2 38e00a03", "5615518 2 e0df0a03"], lines[1:])

    def test_render_puts_one_site_per_line_and_parses_back(self):
        e = {"sha256": "ab", "size": 1, "functionRanges": [[1, 2]],
             "sites": [{"rva": 1, "off": 1, "w": 4, "b": "00", "old": 5, "op": "count", "delta": 0},
                       {"rva": 2, "off": 2, "w": 4, "b": "01", "old": 6, "op": "alloc"}]}
        text = ER.render([e])
        self.assertEqual(e, json.loads(text)["builds"][0])
        self.assertEqual(2, sum(1 for line in text.splitlines() if line.strip().startswith('{"rva"')))


@unittest.skipUnless(HAVE_CAPSTONE, "capstone is not installed")
class ShippedResourceTests(unittest.TestCase):
    """The committed resource, with no DLL: its ops must be identity at the vanilla capacity."""

    @classmethod
    def setUpClass(cls):
        with open(RESOURCE, encoding="utf-8") as f:
            cls.doc = json.load(f)
        cls.entries = cls.doc["builds"]

    def each_build(self):
        self.assertGreater(len(self.entries), 0)
        for entry in self.entries:
            with self.subTest(build=entry["sha256"][:16]):
                self.assertGreater(len(entry["sites"]), 0, "a build with no sites patches nothing")
                yield entry

    def test_v157_build_is_present_with_the_planned_site_count(self):
        self.assertEqual(1, ER.FORMAT)
        entry = next(e for e in self.entries if e["sha256"].startswith("27df81f6a94555be"))
        self.assertEqual("27df81f6a94555bed79d9bd9a61bf523b64066e5fdb0dd9ac69d9eded20bbc26", entry["sha256"])
        self.assertEqual(1673, len(entry["sites"]))

    def test_every_site_is_identity_at_the_vanilla_capacity(self):
        for entry in self.each_build():
            L = layout_of(entry)
            bad = [s["rva"] for s in entry["sites"] if ER.evaluate(s, L, entry["vanillaCapacity"]) != s["old"]]
            self.assertEqual([], bad)

    def test_every_site_old_value_is_in_its_bytes(self):
        for entry in self.each_build():
            for s in entry["sites"]:
                raw = bytes.fromhex(s["b"])
                self.assertEqual(s["old"], int.from_bytes(raw[s["off"]:s["off"] + s["w"]], "little"), hex(s["rva"]))

    def test_every_new_value_at_every_offered_capacity_fits_its_field(self):
        for entry in self.each_build():
            L = layout_of(entry)
            for n in ER.CHECK_CAPACITIES:
                for s in entry["sites"]:
                    lim = 1 << (8 * s["w"] - (1 if s.get("sg") else 0))
                    self.assertTrue(0 <= ER.evaluate(s, L, n) < lim, f"{s['rva']:#x} at {n}")

    def test_function_ranges_are_sorted_and_cover_every_code_site(self):
        for entry in self.each_build():
            ranges = entry["functionRanges"]
            self.assertEqual(sorted(ranges), ranges)
            for s in entry["sites"]:
                if s["op"] in ("compMax", "compBits"):
                    continue
                self.assertTrue(any(a <= s["rva"] < b for a, b in ranges), hex(s["rva"]))


PLAN_GROUPS = {
    "GetMaximumNumberOfAgents": 1, "agent id compression": 2, "allocation size": 2, "capacity count": 24,
    "field displacement": 1423, "field displacement (add imm)": 117,
    "field offset folded into a x8 index": 1, "sub-object tail (cont)": 26, "sub-object tail (pool)": 53,
    "sub-object tail (recs)": 12, "terminal link (C+1)": 8, "unrolled loop count (x10)": 1,
    "unrolled loop count (x3)": 1, "agent buffer size (x8)": 2,
}


class CapstoneInCiTests(unittest.TestCase):
    def test_capstone_is_installed_where_ci_runs_the_tools_tests(self):
        """Every class here skips without capstone, so a CI run that lost it must fail, not pass empty."""
        if os.environ.get("CI") and not HAVE_CAPSTONE:
            self.fail("capstone is not installed in CI; the native agent capacity tests would all skip")


def _installed_inputs():
    if os.environ.get("TAOM_NATIVE_AGENT_IT") != "1":
        return "set TAOM_NATIVE_AGENT_IT=1 to run the installed-DLL test"
    if not HAVE_CAPSTONE:
        return "capstone is not installed"
    if not os.path.exists(DEFAULT_DLL):
        return f"{DEFAULT_DLL} is absent"
    key = Image(DEFAULT_DLL).sha256[:16]
    if not os.path.exists(ML.methods_path(key, os.environ.get("TAOM_GHIDRA_PROJECT_DIR"))):
        return "the engine-method map is absent (run tools/native_decompile.py --engine-method IMBAgent.GetMaximumNumberOfAgents)"
    return None


@unittest.skipIf(_installed_inputs(), _installed_inputs() or "")
class InstalledDllTests(unittest.TestCase):
    """About 30 s per capacity, at every offered capacity. The DLL is under $BANNERLORD_GAME_DIR when it is set. Pins the v1.5.7 numbers; a different engine build skips (no decisions for it)."""

    @classmethod
    def setUpClass(cls):
        cls.project_dir = os.environ.get("TAOM_GHIDRA_PROJECT_DIR")
        img = Image(DEFAULT_DLL)
        if img.sha256[:16] != "27df81f6a94555be":
            raise unittest.SkipTest(f"engine build {img.sha256[:16]} has no pinned expectations")
        cls.decisions = os.path.join(TOOL_DIR, "decisions.json")

    def run_generator(self, n):
        g = MS.generate(DEFAULT_DLL, n, self.decisions, self.project_dir)
        return g["rows"], g["undecided"], g["L"]

    def test_identity_at_vanilla_capacity_changes_nothing(self):
        rows, undecided, L = self.run_generator(2040)
        self.assertEqual([], undecided)
        self.assertEqual(2040, L["capacity"])
        self.assertEqual([], [r for r in rows if r["new"] != r["old"]])
        self.assertEqual([], [r for r in rows if r["new_bytes"] != r["old_bytes"]])

    def test_group_counts_match_the_plan(self):
        rows, undecided, _ = self.run_generator(4080)
        self.assertEqual([], undecided)
        counts = {}
        for r in rows:
            counts[r["group"]] = counts.get(r["group"], 0) + 1
        self.assertEqual(PLAN_GROUPS, counts)
        self.assertEqual(1673, len(rows))
        self.assertEqual(280, len({r["func"] for r in rows if r["func"]}))

    def test_every_offered_capacity_is_decided_and_its_bytes_equal_the_installed_file(self):
        img = Image(DEFAULT_DLL)
        for n in ER.CHECK_CAPACITIES:
            with self.subTest(capacity=n):
                rows, undecided, _ = self.run_generator(n)
                self.assertEqual([], undecided)
                self.assertEqual(1673, len(rows))
                self.assertEqual([], [r["rva"] for r in rows
                                      if img.read(r["rva"], len(r["bytes"]) // 2).hex() != r["bytes"]])


if __name__ == "__main__":
    unittest.main()
