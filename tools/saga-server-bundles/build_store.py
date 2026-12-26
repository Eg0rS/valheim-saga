"""Prepares mod AssetBundles for Saga.ServerMemory.

  build_store.py build  <BepInEx/plugins> <new store folder> [--profile exact|light] [--workers N]
  build_store.py verify <store folder>

The plugin folder is only read. The store folder must not exist: it is filled under a temporary name and renamed
when every bundle has been written and read back.
"""
import argparse
from concurrent.futures import ProcessPoolExecutor
import mmap
import os
from pathlib import Path
import shutil
import struct
import sys
import time

from unityfs import SIGNATURE, Bundle, FormatError, content_hash, fingerprint, need, rewrite

MIB = 1 << 20


def find(path):
    """Yields (offset, length) of LZMA archives: a loose file, or a managed resource with its 4-byte length prefix."""
    size = path.stat().st_size
    if size < 64:
        return
    with open(path, "rb") as f, mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ) as view:
        at = view.find(SIGNATURE)
        while at >= 0:
            step = 8
            try:
                bundle = Bundle(f, at)
                need(at + bundle.size <= size, "Archive is longer than the file")
                step = bundle.size
                length = size if at == 0 else int.from_bytes(view[at - 4:at], "little")
                if bundle.lzma:
                    if length == bundle.size:
                        yield at, length
                    else:
                        print(f"SKIP {path.name}@{at}: resource {length} != archive {bundle.size}", file=sys.stderr)
            except (FormatError, struct.error) as error:
                # The signature also occurs as a string constant in loaders; a real archive has a known version after it.
                if at == 0 or int.from_bytes(view[at + 8:at + 12], "big") in range(5, 12):
                    print(f"SKIP {path.name}@{at}: {error}", file=sys.stderr)
            at = view.find(SIGNATURE, at + step)


def convert(job):
    path, at, length, folder, name, profile = job  # profile is already per bundle
    target = Path(folder) / name
    with open(path, "rb") as f:
        bundle = Bundle(f, at)
        patches, note = [], ""
        if profile == "light":
            from strip_meshes import plan
            try:
                patches, note = plan(bundle)
            except Exception as error:  # an unusual bundle stays exact, it must not stop the build
                patches, note = [], f"оставлен без изменений, {type(error).__name__}: {error}"
        written = rewrite(bundle, target, patches)
    with open(target, "rb") as f:
        ready = Bundle(f)
        need(ready.size == target.stat().st_size, "Written size")
        need(ready.nodes == bundle.nodes and ready.length == bundle.length, "Written directory")
        need(content_hash(ready) == written, "Read-back mismatch")
    return name, target.stat().st_size, "stripped" if patches else "exact", bundle.length, note


def build(plugins, store, profile, workers, keep=()):
    plugins, store = plugins.resolve(strict=True), store.resolve()
    need(not store.exists(), f"{store} уже существует, укажите новую папку")
    need(plugins != store and plugins not in store.parents, "Хранилище не должно лежать внутри plugins")
    started = time.time()
    jobs, origins, sizes = [], {}, {}
    pending = store.with_name(store.name + ".partial")
    pending.mkdir(parents=True)  # an old partial folder is reported, never silently reused
    try:
        for path in sorted(p for p in plugins.rglob("*") if p.is_file()):
            for at, length in find(path):
                with open(path, "rb") as f:
                    mark = fingerprint(f, at, length)
                rel = path.relative_to(plugins).as_posix()
                if mark in origins:
                    continue
                origins[mark], sizes[mark] = f"{rel}@{at}" if at else rel, length
                kind = "exact" if any(k.casefold() in rel.casefold() for k in keep) else profile
                jobs.append((str(path), at, length, str(pending), mark[:32] + ".bundle", kind))
        need(jobs, "LZMA-бандлы не найдены")
        need(len({j[4] for j in jobs}) == len(jobs), "Совпали имена файлов")
        jobs.sort(key=lambda j: -j[2])
        marks = {m[:32] + ".bundle": m for m in origins}
        rows, unpacked = [], 0
        with ProcessPoolExecutor(workers) as pool:
            for name, size, kind, length, note in pool.map(convert, jobs):
                mark = marks[name]
                rows.append((mark, sizes[mark], name, size, kind, origins[mark]))
                unpacked += length
                if note:
                    print(f"{origins[mark]}: {note}", flush=True)
        rows.sort(key=lambda r: r[5])
        with open(pending / "index.tsv", "w", encoding="utf-8", newline="\n") as out:
            out.write(f"RPSB1\t{profile}\t{len(rows)}\n")
            for row in rows:
                out.write("\t".join(map(str, row)) + "\n")
        os.replace(pending, store)
    except BaseException:
        shutil.rmtree(pending, ignore_errors=True)
        raise
    print(f"OK bundles={len(rows)} source_mib={sum(r[1] for r in rows)//MIB} unpacked_mib={unpacked//MIB} "
          f"store_mib={sum(r[3] for r in rows)//MIB} seconds={time.time()-started:.0f}")


def verify(store):
    lines = (store / "index.tsv").read_text("utf-8").splitlines()
    head = lines[0].split("\t")
    need(len(head) == 3 and head[0] == "RPSB1" and int(head[2]) == len(lines) - 1, "index.tsv")
    names = {"index.tsv"}
    for line in lines[1:]:
        _, _, name, size, _, _ = line.split("\t")
        path = store / name
        need(path.name == name and path.stat().st_size == int(size), name)
        with open(path, "rb") as f:
            bundle = Bundle(f)
            need(not bundle.lzma and bundle.size == int(size), name)
            for _ in bundle.data():
                pass
        names.add(name)
    extra = {p.name for p in store.iterdir()} - names
    need(not extra, f"Лишние файлы: {sorted(extra)[:3]}")
    print(f"OK bundles={len(lines)-1} profile={head[1]}")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    make = commands.add_parser("build")
    make.add_argument("plugins", type=Path)
    make.add_argument("store", type=Path)
    make.add_argument("--profile", choices=("exact", "light"), default="exact")
    make.add_argument("--workers", type=int, default=3)
    make.add_argument("--keep", action="append", default=[], metavar="TEXT",
                      help="light: leave bundles whose path contains TEXT exact, may be repeated")
    commands.add_parser("verify").add_argument("store", type=Path)
    args = parser.parse_args()
    try:
        if args.command == "build":
            build(args.plugins, args.store, args.profile, max(1, args.workers), args.keep)
        else:
            verify(args.store)
    except (FormatError, OSError) as error:
        print("ОШИБКА", error, file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
