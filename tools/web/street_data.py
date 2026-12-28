"""The game's data, cut so that a new build sends only what is new in it.

Unity's web build is one file: a small table and a few files, by far the largest of them `data.unity3d`, a UnityFS
archive packed with LZ4 in blocks of 128 KB counted from its first byte. One new script near its start moves every byte
after it, every block then packs to something else, and a returning visitor downloads 330 MB again for a change of 100 KB.

`repack` packs the same archive anew with blocks that begin where the content says so (a rolling hash over 32 bytes), at
most 128 KB as Unity packs them: what has not changed packs to the same bytes wherever it lies. `parts` then cuts the
whole file into pieces of a few MB at such places. The page keeps every piece under the name of its own content
(webgl_living.html), so only pieces that are new are fetched. The archive's files are the same byte for byte: `repack`
unpacks what it has made and compares.
"""
from __future__ import annotations

import hashlib
import multiprocessing
import os
import shutil
import struct
import tempfile
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import lz4.block
import numpy as np

MARK = b"UnityWebData1.0\0"
BLOCK = 1 << 17                                    # what Unity packs at a time, and the most its reader is ever given
LEAST = 1 << 16
_table = np.random.default_rng(20261228).integers(0, 2**32, 256, dtype=np.uint32)


def _edges(a: np.ndarray, bits: int) -> np.ndarray:
    """Every place where the 32 bytes before it hash to `bits` zeros: the same places in the same content, wherever it lies."""
    found, step = [], 1 << 24
    for s in range(0, len(a), step):
        first = max(0, s - 31)
        x = _table[np.asarray(a[first:s + step])]
        for k in (1, 2, 4, 8, 16):
            y = x.copy()
            y[k:] += x[:-k] << np.uint32(k)
            x = y
        found.append(np.flatnonzero((x[s - first:] >> np.uint32(32 - bits)) == 0) + s + 1)
    return np.concatenate(found) if found else np.zeros(0, np.int64)


def _blocks(data: np.ndarray) -> list[tuple[int, int]]:
    out, at, n = [], 0, len(data)
    for p in map(int, _edges(data, 15)):
        while p - at > BLOCK:
            out.append((at, at + BLOCK))
            at += BLOCK
        if p - at >= LEAST:
            out.append((at, p))
            at = p
    while n - at > BLOCK:
        out.append((at, at + BLOCK))
        at += BLOCK
    if at < n:
        out.append((at, n))
    return out


def _open(path: str) -> np.ndarray:
    return np.memmap(path, np.uint8, "r")


def _pack(job: tuple[str, int, int]) -> tuple[bytes, int]:
    path, lo, hi = job
    raw = _open(path)[lo:hi].tobytes()
    small = lz4.block.compress(raw, mode="high_compression", compression=12, store_size=False)
    return (small, 3) if len(small) < len(raw) else (raw, 0)


def _unpack(job: tuple[str, int, int, int, int, str, int, bool]) -> bool:
    """One block of the archive at `path` onto its place in the unpacked file, or compared with what lies there."""
    path, at, size, raw, kind, whole, to, compare = job
    data = _open(path)[at:at + size].tobytes()
    data = lz4.block.decompress(data, uncompressed_size=raw) if kind in (2, 3) else data
    if compare:
        return data == _open(whole)[to:to + raw].tobytes()
    with open(whole, "r+b") as f:
        f.seek(to)
        f.write(data)
    return True


class Archive:
    """A UnityFS archive (version 7 or 8) lying at `start` in a file: its header, its files, and where its blocks are."""

    def __init__(self, path: str, start: int, length: int):
        self.path, data = path, _open(path)
        head = data[start:start + 256].tobytes()
        if not head.startswith(b"UnityFS\0"):
            raise ValueError("not a UnityFS archive")
        self.version = struct.unpack_from(">I", head, 8)[0]
        end = head.index(0, head.index(0, 12) + 1) + 1
        self.names = head[12:end]                  # the engine's two version words
        size, packed, raw, self.flags = struct.unpack_from(">QIII", head, end)
        if self.version not in (7, 8) or size != length or self.flags & 0xBF not in (2, 3) or not self.flags & 0x40:
            raise ValueError(f"an archive of a kind this does not know: version {self.version}, flags {self.flags:#x}")
        at = -(-(end + 20) // 16) * 16
        info = lz4.block.decompress(data[start + at:start + at + packed].tobytes(), uncompressed_size=raw)
        at += packed
        if self.flags & 0x200:
            at = -(-at // 16) * 16
        self.first, self.hash, n, q = at, info[:16], struct.unpack_from(">I", info, 16)[0], 20
        self.blocks, self.kind, to = [], 0, 0      # where each lies in the file, how long, how long unpacked, how packed, and its place unpacked
        for _ in range(n):
            u, c, f = struct.unpack_from(">IIH", info, q)
            q += 10
            self.blocks.append((start + at, c, u, f & 63, to))
            self.kind = f & ~63
            at += c
            to += u
        if at != length:
            raise ValueError("the archive's blocks do not fill it")
        self.raw, self.nodes, self.files = to, info[q:], []
        m, q = struct.unpack_from(">I", info, q)[0], q + 4
        for _ in range(m):
            o, s, _f = struct.unpack_from(">QQI", info, q)
            end = info.index(0, q + 20)
            self.files.append((o, s, info[q + 20:end].decode()))
            q = end + 1

    def jobs(self, whole: str, compare: bool):
        return [(self.path, at, size, raw, kind, whole, to, compare) for at, size, raw, kind, to in self.blocks]

    def head(self, blocks: list[tuple[int, int, int]]) -> bytes:
        """Everything before the first block, for blocks of these sizes (packed, unpacked, how)."""
        info = self.hash + struct.pack(">I", len(blocks)) + b"".join(struct.pack(">IIH", raw, size, self.kind | k) for size, raw, k in blocks) + self.nodes
        packed = lz4.block.compress(info, mode="high_compression", compression=12, store_size=False)
        head = b"UnityFS\0" + struct.pack(">I", self.version) + self.names
        at = -(-(len(head) + 20) // 16) * 16
        body = at + len(packed)
        body += -body % 16 if self.flags & 0x200 else 0
        head += struct.pack(">QIII", body + sum(size for size, _, _ in blocks), len(packed), len(info), self.flags)
        return (head.ljust(at, b"\0") + packed).ljust(body, b"\0")


def _table_of(path: str) -> list[tuple[int, int, str]]:
    data = _open(path)[:1 << 16].tobytes()
    if not data.startswith(MARK):
        raise ValueError("not a Unity web data file")
    end, at, out = struct.unpack_from("<I", data, len(MARK))[0], len(MARK) + 4, []
    while at < end:
        o, s, n = struct.unpack_from("<III", data, at)
        out.append((o, s, data[at + 12:at + 12 + n].decode()))
        at += 12 + n
    return out


def repack(source: Path, to: Path) -> tuple[list[int], list[int]]:
    """Write the same data file with its archive packed in blocks that follow the content. Returns where it has to be
    cut, and where it may be. The archive holds a gigabyte, so it is unpacked onto the disk and read from there."""
    source = str(source)
    data, files = _open(source), []
    fork = multiprocessing.get_context("fork")
    with tempfile.TemporaryDirectory(dir=to.parent) as room, ProcessPoolExecutor(max_workers=8, mp_context=fork) as many:
        for i, (o, s, name) in enumerate(_table_of(source)):
            if not name.endswith(".unity3d"):
                files.append((name, source, o, s, 0, []))
                continue
            old, whole, body = Archive(source, o, s), f"{room}/{i}.raw", f"{room}/{i}.unity3d"
            with open(whole, "wb") as f:
                f.truncate(old.raw)
            if not all(many.map(_unpack, old.jobs(whole, False), chunksize=64)):
                raise ValueError("the archive would not unpack")
            places = [(f + a, f + b) for f, size, _ in old.files for a, b in _blocks(_open(whole)[f:f + size])]
            if [p[0] for p in places] != [0] + [p[1] for p in places[:-1]] or places[-1][1] != old.raw:
                raise ValueError("the archive's files do not lie one after the other")
            sizes, may, at = [], [], 0
            with open(body + ".blocks", "wb") as f:
                for (b, k), (lo, hi) in zip(many.map(_pack, [(whole, lo, hi) for lo, hi in places], chunksize=16), places):
                    f.write(b)
                    at += len(b)
                    sizes.append((len(b), hi - lo, k))
                    if hashlib.sha256(b).digest()[0] < 8:      # any block may end a piece that says so by its content
                        may.append(at)
            head = old.head(sizes)
            with open(body, "wb") as f, open(body + ".blocks", "rb") as g:
                f.write(head)
                shutil.copyfileobj(g, f, 1 << 24)
            os.remove(body + ".blocks")
            new = Archive(body, 0, len(head) + at)
            if new.files != old.files or new.raw != old.raw or not all(many.map(_unpack, new.jobs(whole, True), chunksize=64)):
                raise ValueError("the archive did not come out as it went in")
            os.remove(whole)
            files.append((name, body, 0, len(head) + at, len(head), [len(head) + m for m in may]))      # its table is new with every build: a piece to itself
        start = at = len(MARK) + 4 + sum(12 + len(name.encode()) for name, *_ in files)
        must, may = [], []
        with open(to, "wb") as f:
            f.write(MARK + struct.pack("<I", start))
            for name, _, _, size, _, _ in files:
                f.write(struct.pack("<III", at, size, len(name.encode())) + name.encode())
                at += size
            at = start
            for _, path, o, size, first, cut in files:
                body = data if path == source else _open(path)
                for p in range(o, o + size, 1 << 24):
                    f.write(body[p:min(p + (1 << 24), o + size)].tobytes())
                must += [at, at + first]
                may += [at + c for c in cut]
                at += size
    return must, may


def parts(size: int, must: list[int], may: list[int], least: int = 3 << 19, most: int = 8 << 20) -> list[tuple[int, int]]:
    """The file in pieces of a few MB. A piece ends where it must, or at the first place it may once it is long enough."""
    out, at, ends = [], 0, set(must) | {size}
    for p in sorted(ends | set(may)):
        while p - at > most:
            out.append((at, at + most))
            at += most
        if p > at and (p in ends or p - at >= least):
            out.append((at, p))
            at = p
    return out
