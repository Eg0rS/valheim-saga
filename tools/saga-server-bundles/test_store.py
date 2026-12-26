import contextlib
import hashlib
import io
import lzma
import os
from pathlib import Path
import random
import struct
import tempfile
import unittest

import build_store
import unityfs
from unityfs import Bundle, FormatError, content_hash, fingerprint, patched, rewrite


def content(seed, size):
    rng = random.Random(seed)
    out = bytearray()
    while len(out) < size:
        out += rng.randbytes(700) + bytes(rng.randrange(5000)) + b"mesh" * rng.randrange(400)
    return bytes(out[:size])


def archive(data, version=7, padding=False, at_end=False, method="lzma", revision=b"6000.0.75f1", aligned=None):
    """An LZMA archive laid out the way Unity's build pipeline writes it."""
    if method == "lzma":
        spec = dict(id=lzma.FILTER_LZMA1, dict_size=1 << 19, lc=3, lp=0, pb=2)
        body = bytes([(2 * 5 + 0) * 9 + 3]) + struct.pack("<I", 1 << 19) + lzma.compress(data, lzma.FORMAT_RAW, filters=[spec])
        flag = 0x41
    else:
        body, flag = data, 0x40
    half = len(data) // 2
    nodes = struct.pack(">i", 2) + struct.pack(">qqI", 0, half, 4) + b"CAB-a\0" + struct.pack(">qqI", half, len(data) - half, 0) + b"CAB-a.resS\0"
    info = bytes(16) + struct.pack(">iIIH", 1, len(data), len(body), flag) + nodes
    flags = 0x40 | (0x200 if padding else 0) | (0x80 if at_end else 0)
    head = b"UnityFS\0" + struct.pack(">I", version) + b"5.x.x\0" + revision + b"\0"
    size = 0
    for _ in range(2):
        out = head + struct.pack(">qIII", size, len(info), len(info), flags)
        if version >= 7 if aligned is None else aligned:
            out += bytes(-len(out) % 16)
        if not at_end:
            out += info
        if padding:
            out += bytes(-len(out) % 16)
        out += body
        if at_end:
            out += info
        size = len(out)
    return out


class Container(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(dir=os.environ.get("RP_TEST_TMP"))
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)

    def test_round_trip_of_every_layout(self):
        data = content(1, 700_001)
        for version, padding, at_end in ((6, False, False), (7, False, False), (8, True, False), (7, False, True), (8, True, True)):
            with self.subTest(version=version, padding=padding, at_end=at_end):
                source = Bundle(io.BytesIO(archive(data, version, padding, at_end)))
                self.assertTrue(source.lzma)
                target = self.root / f"{version}{padding}{at_end}"
                self.assertEqual(rewrite(source, target), hashlib.sha256(data).hexdigest())
                with open(target, "rb") as f:
                    ready = Bundle(f)
                    self.assertFalse(ready.lzma)
                    self.assertEqual((ready.nodes, ready.engine, ready.revision, ready.version),
                                     (source.nodes, source.engine, source.revision, version))
                    self.assertEqual(ready.size, target.stat().st_size)
                    self.assertTrue(all(b[0] == 131072 for b in ready.blocks[:-1]))
                    self.assertEqual(content_hash(ready), hashlib.sha256(data).hexdigest())

    def test_late_2019_padding(self):
        data = content(10, 200_000)
        for aligned in (True, False):
            with self.subTest(aligned=aligned):
                blob = archive(data, 6, revision=b"2019.4.40f1", aligned=aligned)
                source = Bundle(io.BytesIO(blob))
                self.assertEqual(source.aligned, aligned)
                target = self.root / str(aligned)
                rewrite(source, target)
                with open(target, "rb") as f:
                    self.assertEqual(content_hash(Bundle(f)), hashlib.sha256(data).hexdigest())

    def test_unitypy_reads_the_result(self):
        import UnityPy
        data = content(2, 400_000)
        target = self.root / "b"
        rewrite(Bundle(io.BytesIO(archive(data, 8, True))), target)
        env = UnityPy.load(target.read_bytes())
        files = env.file.files
        self.assertEqual(sorted(files), ["CAB-a", "CAB-a.resS"])
        self.assertEqual(bytes(files["CAB-a.resS"].bytes), data[200_000:])

    def test_truncated_source_is_refused(self):
        whole = archive(content(3, 300_000))
        for cut in (20, 90, len(whole) - 5000):
            with self.subTest(cut=cut), self.assertRaises((FormatError, struct.error, lzma.LZMAError)):
                rewrite(Bundle(io.BytesIO(whole[:cut])), self.root / f"cut{cut}")

    def test_patches_cross_piece_borders(self):
        data = content(4, 10_000)
        patches = [(0, b"AB"), (995, b"0123456789"), (3000, bytes(2500)), (9999, b"Z")]
        want = bytearray(data)
        for at, value in patches:
            want[at:at + len(value)] = value
        pieces = [data[i:i + 1000] for i in range(0, len(data), 1000)]
        self.assertEqual(b"".join(patched(pieces, patches)), bytes(want))
        with self.assertRaises(FormatError):
            list(patched([data], [(0, b"abc"), (2, b"d")]))
        with self.assertRaises(FormatError):
            list(patched([data], [(9_999, b"ab")]))

    def test_fingerprint_golden_values(self):
        # The same numbers are asserted by tests/SharedTests.cs.
        for size, value in GOLDEN.items():
            data = bytes((i * 31 + (i >> 8)) & 255 for i in range(size))
            self.assertEqual(fingerprint(io.BytesIO(b"pad" + data), 3, size), value, size)


class Whole(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(dir=os.environ.get("RP_TEST_TMP"))
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.plugins = self.root / "plugins"
        (self.plugins / "Mod").mkdir(parents=True)

    def build(self, store, **kw):
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            build_store.build(self.plugins, store, kw.get("profile", "exact"), 1)

    def test_finds_resources_and_loose_files(self):
        one, two, three = (archive(content(s, 300_000 + s)) for s in (5, 6, 7))
        res = lambda b: struct.pack("<I", len(b)) + b
        dll = b"MZ" + bytes(500) + b"UnityFS\0 constant" + res(one) + bytes(9) + res(two) + res(one)
        (self.plugins / "Mod" / "Mod.dll").write_bytes(dll)
        (self.plugins / "loose").write_bytes(three)
        (self.plugins / "plain").write_bytes(archive(content(8, 5000), method="none"))
        (self.plugins / "note.txt").write_text("x" * 100)
        store = self.root / "store"
        self.build(store)
        lines = (store / "index.tsv").read_text("utf-8").splitlines()
        self.assertEqual(lines[0], "RPSB1\texact\t3")
        rows = {l.split("\t")[0]: l.split("\t") for l in lines[1:]}
        for blob in (one, two, three):
            row = rows[fingerprint(io.BytesIO(blob), 0, len(blob))]
            self.assertEqual((int(row[1]), row[4]), (len(blob), "exact"))
            with open(store / row[2], "rb") as f:
                self.assertEqual(content_hash(Bundle(f)), content_hash(Bundle(io.BytesIO(blob))))
        with contextlib.redirect_stdout(io.StringIO()):
            build_store.verify(store)
        victim = store / lines[1].split("\t")[2]
        data = bytearray(victim.read_bytes())
        victim.write_bytes(data[:-1])
        with self.assertRaises(FormatError):
            build_store.verify(store)
        with self.assertRaises(FormatError):
            self.build(store)

    def test_failure_leaves_nothing(self):
        blob = bytearray(archive(content(9, 300_000)))
        blob[-60_000:-59_000] = bytes(1000)
        (self.plugins / "broken").write_bytes(blob)
        store = self.root / "store"
        with self.assertRaises(Exception):
            self.build(store)
        self.assertEqual([p.name for p in self.root.iterdir()], ["plugins"])


GOLDEN = {
    0: "89f354384f971dee3874cd0acf48f7311a0678565b4690cf08a3f1bedce22b74",
    5: "4eb327b181f2c9771a61c6ca108e924c914d7376e6cddfd5648b23e66e88ed16",
    262_144: "e14a4e23a77188016865cab148e9096b8bcc188f7c10f58f8c89e875448218b0",
    262_145: "c482f6b1de8f9698f456d50b567676a4f3b94e4022b1c3f866ac635880fa81a7",
    1_000_003: "c58723397e96a19b1e3cfc4f66485fa2a75526bcb9ed7c0bd502894cd0205821",
}


if __name__ == "__main__":
    unittest.main()
