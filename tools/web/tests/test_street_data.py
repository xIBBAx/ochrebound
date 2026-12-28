"""The game's data in pieces that follow its content (street_data.py): nothing in it changes, and an insertion near its start leaves nearly all pieces as they were."""
import hashlib
from pathlib import Path
import struct
import tempfile
import unittest

import lz4.block
import numpy as np

import street_data


def archive(files: list[tuple[str, bytes]]) -> bytes:
    """A UnityFS archive as Unity's web build writes it: version 8, LZ4 in blocks of 128 KB counted from the first byte."""
    whole, at, nodes = b"".join(b for _, b in files), 0, struct.pack(">I", len(files))
    for name, body in files:
        nodes += struct.pack(">QQI", at, len(body), 4) + name.encode() + b"\0"
        at += len(body)
    blocks = [whole[i:i + street_data.BLOCK] for i in range(0, len(whole), street_data.BLOCK)]
    packed = [lz4.block.compress(b, mode="high_compression", store_size=False) for b in blocks]
    info = bytes(16) + struct.pack(">I", len(blocks)) + b"".join(struct.pack(">IIH", len(b), len(p), 3) for b, p in zip(blocks, packed)) + nodes
    small = lz4.block.compress(info, mode="high_compression", store_size=False)
    head = b"UnityFS\0" + struct.pack(">I", 8) + b"5.x.x\0" + b"6000.6.10f1\0"
    at = -(-(len(head) + 20) // 16) * 16
    body = at + len(small) + -(at + len(small)) % 16
    head += struct.pack(">QIII", body + sum(map(len, packed)), len(small), len(info), 0x243)
    return (head.ljust(at, b"\0") + small).ljust(body, b"\0") + b"".join(packed)


def data_file(entries: list[tuple[str, bytes]]) -> bytes:
    head = len(street_data.MARK) + 4 + sum(12 + len(n) for n, _ in entries)
    out, at = [street_data.MARK, struct.pack("<I", head)], head
    for name, body in entries:
        out.append(struct.pack("<III", at, len(body), len(name)) + name.encode())
        at += len(body)
    return b"".join(out + [body for _, body in entries])


class StreetData(unittest.TestCase):
    def setUp(self):
        self.room = tempfile.TemporaryDirectory()
        self.addCleanup(self.room.cleanup)
        rng = np.random.default_rng(7)
        self.textures = (rng.integers(0, 256, 24 << 20, dtype=np.uint8) & np.repeat(rng.integers(0, 256, 3 << 13, dtype=np.uint8), 1024)).tobytes()

    def pieces(self, scripts: bytes):
        source, to = Path(self.room.name) / "in.data", Path(self.room.name) / "out.data"
        source.write_bytes(data_file([("data.unity3d", archive([("globalgamemanagers.assets", scripts), ("sharedassets0.assets", self.textures)])), ("global-metadata.dat", scripts[::-1])]))
        must, may = street_data.repack(source, to)
        whole = to.read_bytes()
        cuts = street_data.parts(len(whole), must, may, least=1 << 18, most=1 << 21)
        self.assertEqual(cuts[0][0], 0)
        self.assertEqual(cuts[-1][1], len(whole))
        self.assertTrue(all(a[1] == b[0] for a, b in zip(cuts, cuts[1:])), "the pieces lie end to end")
        self.assertTrue(all(b - a <= 1 << 21 for a, b in cuts))
        return str(to), [hashlib.sha256(whole[a:b]).hexdigest() for a, b in cuts]

    def test_what_is_in_it_stays_the_same_and_blocks_are_never_longer_than_unitys(self):
        path, _ = self.pieces(b"one script" * 5000)
        table = street_data._table_of(path)
        self.assertEqual([name for _, _, name in table], ["data.unity3d", "global-metadata.dat"])
        made = street_data.Archive(path, table[0][0], table[0][1])
        self.assertTrue(all(raw <= street_data.BLOCK for _, _, raw, _, _ in made.blocks))
        data = Path(path).read_bytes()
        whole = b"".join(lz4.block.decompress(data[at:at + size], uncompressed_size=raw) if kind else data[at:at + size] for at, size, raw, kind, _ in made.blocks)
        self.assertEqual(whole, b"one script" * 5000 + self.textures)
        self.assertEqual(data[table[1][0]:], (b"one script" * 5000)[::-1])

    def test_a_new_script_near_the_start_leaves_most_pieces_as_they_were(self):
        _, before = self.pieces(b"one script" * 5000)
        _, after = self.pieces(b"one script" * 5000 + b"and another of 37 bytes, to move it all")
        new = [p for p in after if p not in set(before)]
        self.assertGreater(len(after), 12)
        self.assertLessEqual(len(new), 5, "the two tables, the scripts, and the piece that holds the seam")

    def test_an_archive_of_another_kind_stops_the_packaging(self):
        source = Path(self.room.name) / "bad.data"
        for body in (b"UnityFS\0" + struct.pack(">I", 6) + b"5.x.x\0x\0" + struct.pack(">QIII", 400, 0, 0, 0x43) + bytes(360), b"not an archive" + bytes(400)):
            source.write_bytes(data_file([("data.unity3d", body)]))
            with self.assertRaises(ValueError):
                street_data.repack(source, Path(self.room.name) / "out.data")


if __name__ == "__main__":
    unittest.main()
