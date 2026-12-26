"""Streaming UnityFS container conversion: LZMA in, 128 KiB LZ4 chunks out. Asset data is not interpreted here."""
import hashlib
import io
import lzma
import shutil
import struct

import lz4.block

SIGNATURE = b"UnityFS\0"
CHUNK = 128 * 1024
NONE, LZMA, LZ4, LZ4HC = 0, 1, 2, 3
INFO_AT_END, INFO_PADDING = 0x80, 0x200


class FormatError(ValueError):
    pass


def need(ok, text):
    if not ok:
        raise FormatError(text)


def _cstr(f, limit=64):
    out = bytearray()
    while True:
        c = f.read(1)
        need(c and len(out) < limit, "Broken header string")
        if c == b"\0":
            return bytes(out)
        out += c


def fingerprint(f, base, length):
    """Same function as Shared/Fingerprint.cs."""
    edge, window, windows = 64 * 1024, 4 * 1024, 32
    h = hashlib.sha256(b"RPFP1" + struct.pack("<q", length))

    def add(at, count):
        f.seek(base + at)
        data = f.read(count)
        need(len(data) == count, "Source is truncated")
        h.update(data)

    if length <= 256 * 1024:
        add(0, length)
    else:
        add(0, edge)
        for i in range(1, windows + 1):
            add((length - window) // (windows + 1) * i, window)
        add(length - edge, edge)
    return h.hexdigest()


class Bundle:
    """Header, block table and directory of one UnityFS archive located at `base` in an open file."""

    def __init__(self, f, base=0):
        self.f, self.base = f, base
        f.seek(base)
        need(f.read(8) == SIGNATURE, "Not UnityFS")
        self.version = struct.unpack(">I", f.read(4))[0]
        need(self.version in (6, 7, 8), f"UnityFS version {self.version}")
        self.engine, self.revision = _cstr(f), _cstr(f)
        self.size, packed, unpacked, self.flags = struct.unpack(">qIII", f.read(20))
        need(self.flags & 0x40, "Separate directory is not supported")
        need(0 < packed < 1 << 26 and 0 < unpacked < 1 << 26, "Block info size")
        after = f.tell() - base
        # Late 2019.4 patches pad the header without a new format version, so version 6 may have either layout.
        layouts = (True,) if self.version >= 7 else (False, True) if self.revision >= b"2019.4" else (False,)
        for self.aligned in layouts:
            try:
                self._read_info(after, packed, unpacked)
                return
            except (FormatError, struct.error, ValueError) as error:
                problem = error
        raise FormatError(f"Block info: {problem}") from problem

    def _read_info(self, after, packed, unpacked):
        if self.aligned:
            after = (after + 15) & ~15
        if self.flags & INFO_AT_END:
            info_at, data_at = self.size - packed, after
        else:
            info_at, data_at = after, after + packed
        if self.flags & INFO_PADDING:
            data_at = (data_at + 15) & ~15
        self.f.seek(self.base + info_at)
        info = self.f.read(packed)
        need(len(info) == packed, "Truncated block info")
        method = self.flags & 0x3F
        if method in (LZ4, LZ4HC):
            try:
                info = lz4.block.decompress(info, uncompressed_size=unpacked)
            except lz4.block.LZ4BlockError as error:
                raise FormatError(f"Block info: {error}") from error
        elif method == LZMA:
            source = io.BytesIO(info)
            info = b"".join(_lzma_stream(source.read(5), source.read, unpacked))
        else:
            need(method == NONE, "Block info compression")
        need(len(info) == unpacked, "Block info length")
        self.info_hash = info[:16]
        count, pos = struct.unpack_from(">i", info, 16)[0], 20
        need(0 < count < 1 << 22, "Block count")
        self.blocks = []
        for _ in range(count):
            self.blocks.append(struct.unpack_from(">IIH", info, pos))
            pos += 10
        self.directory = info[pos:]
        nodes, pos = struct.unpack_from(">i", info, pos)[0], pos + 4
        self.nodes = []
        for _ in range(nodes):
            offset, size, flags = struct.unpack_from(">qqI", info, pos)
            pos += 20
            end = info.index(b"\0", pos)
            self.nodes.append((offset, size, flags, info[pos:end].decode()))
            pos = end + 1
        need(pos == len(info), "Trailing block info")
        self.length = sum(b[0] for b in self.blocks)
        need(all(o >= 0 and s >= 0 and o + s <= self.length for o, s, _, _ in self.nodes), "Node bounds")
        self.data_at = data_at
        need(data_at + sum(b[1] for b in self.blocks) <= self.size, "Archive bounds")

    @property
    def lzma(self):
        return any(b[2] & 0x3F == LZMA for b in self.blocks)

    def data(self):
        """Yields the unpacked data area in bounded pieces."""
        at = self.base + self.data_at
        for unpacked, packed, flags in self.blocks:
            method = flags & 0x3F
            self.f.seek(at)
            if method == LZMA:
                yield from self._lzma_block(unpacked, packed)
            elif method in (LZ4, LZ4HC):
                yield lz4.block.decompress(self.f.read(packed), uncompressed_size=unpacked)
            else:
                need(method == NONE and packed == unpacked, "Block compression")
                left = packed
                while left:
                    piece = self.f.read(min(left, 1 << 20))
                    need(piece, "Truncated block")
                    left -= len(piece)
                    yield piece
            at += packed

    def _lzma_block(self, unpacked, packed):
        head = self.f.read(5)
        left = packed - 5

        def read(n):
            nonlocal left
            piece = self.f.read(min(n, left))
            left -= len(piece)
            return piece
        yield from _lzma_stream(head, read, unpacked)


def _lzma_stream(head, read, unpacked):
    need(len(head) == 5 and head[0] < 225, "LZMA properties")
    lc, rest = head[0] % 9, head[0] // 9
    decoder = lzma.LZMADecompressor(lzma.FORMAT_RAW, filters=[dict(
        id=lzma.FILTER_LZMA1, dict_size=max(4096, struct.unpack("<I", head[1:])[0]), lc=lc, lp=rest % 5, pb=rest // 5)])
    done = 0
    while done < unpacked:
        feed = read(1 << 20) if decoder.needs_input else b""
        piece = decoder.decompress(feed, max_length=min(1 << 22, unpacked - done))
        need(piece or feed or not decoder.needs_input, "LZMA data ends early")
        done += len(piece)
        if piece:
            yield piece


def patched(pieces, patches):
    """Overlays sorted, non-overlapping (offset, bytes) patches on a stream without changing its length."""
    at, queue = 0, sorted(patches)
    need(all(a[0] + len(a[1]) <= b[0] for a, b in zip(queue, queue[1:])), "Overlapping patches")
    index = 0
    for piece in pieces:
        end = at + len(piece)
        if index < len(queue) and queue[index][0] < end:
            piece = bytearray(piece)
            k = index
            while k < len(queue) and queue[k][0] < end:
                offset, data = queue[k]
                lo, hi = max(offset, at), min(offset + len(data), end)
                piece[lo - at:hi - at] = data[lo - offset:hi - offset]
                if offset + len(data) <= end:
                    index = k + 1
                k += 1
        yield bytes(piece)
        at = end
    need(index == len(queue), "Patch is outside the data")


def _chunks(pieces):
    hold = bytearray()
    for piece in pieces:
        hold += piece
        full = len(hold) - len(hold) % CHUNK
        for i in range(0, full, CHUNK):
            yield bytes(hold[i:i + CHUNK])
        del hold[:full]
    if hold:
        yield bytes(hold)


def rewrite(bundle, target, patches=(), level=6):
    """Writes the archive with LZ4 chunks. Returns SHA-256 of the unpacked data that went in."""
    digest, table, body = hashlib.sha256(), [], target.with_suffix(".body")
    try:
        with open(body, "wb") as out:
            for chunk in _chunks(patched(bundle.data(), patches)):
                digest.update(chunk)
                packed = lz4.block.compress(chunk, mode="high_compression", compression=level, store_size=False)
                method = LZ4HC
                if len(packed) >= len(chunk):
                    packed, method = chunk, NONE
                table.append(struct.pack(">IIH", len(chunk), len(packed), method))
                out.write(packed)
        info = bundle.info_hash + struct.pack(">i", len(table)) + b"".join(table) + bundle.directory
        packed = lz4.block.compress(info, mode="high_compression", compression=9, store_size=False)
        flags = bundle.flags & ~0x3F & ~INFO_AT_END | LZ4HC
        head = SIGNATURE + struct.pack(">I", bundle.version) + bundle.engine + b"\0" + bundle.revision + b"\0"

        def layout(size):
            data = head + struct.pack(">qIII", size, len(packed), len(info), flags)
            if bundle.aligned:
                data += bytes(-len(data) % 16)
            data += packed
            if flags & INFO_PADDING:
                data += bytes(-len(data) % 16)
            return data
        total = len(layout(0)) + body.stat().st_size
        with open(target, "wb") as out, open(body, "rb") as source:
            out.write(layout(total))
            shutil.copyfileobj(source, out, 1 << 20)
    finally:
        body.unlink(missing_ok=True)
    return digest.hexdigest()


def content_hash(bundle):
    digest = hashlib.sha256()
    for piece in bundle.data():
        digest.update(piece)
    return digest.hexdigest()
