"""Create local, deterministic Saga artifacts. This tool cannot upload or deploy anything."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import struct
from urllib.parse import urlparse
import zipfile

ROOT = Path(__file__).resolve().parents[1]
META = Path(__file__).with_name("distribution.json")
DATE = (2026, 12, 26, 0, 0, 0)


def get_name(filename):
    p = PurePosixPath(filename)
    if not filename or '\\' in filename or ':' in filename or '..' in p.parts or p.is_absolute() or str(p) != filename:
        raise ValueError(f"Unsafe package member {filename!r}")
    return filename


def text(p):
    return p.read_text(encoding="utf-8-sig").strip() + "\n"


def asset(base, path):
    f = base / get_name(path)
    if not f.is_file() or not f.resolve().is_relative_to(base.resolve()):
        raise ValueError(f"Missing file in the build tree: {path}")
    return f.read_bytes()


def archive(path, files):
    if len({s.casefold() for s in files}) != len(files):
        raise ValueError("Duplicate archive member")
    path.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_DEFLATED) as z:
        for name, value in sorted(files.items()):
            info = zipfile.ZipInfo(get_name(name), DATE)
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            b = value if isinstance(value, bytes) else value.encode("utf-8")
            z.writestr(info, b, compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)
    with zipfile.ZipFile(path) as z:
        if z.testzip() is not None or set(z.namelist()) != files.keys():
            raise ValueError("Archive verification failed")
    return hashlib.sha256(path.read_bytes()).hexdigest()


def manifest(name, meta, website):
    desc = meta["summary"]
    if not re.fullmatch(r"[A-Za-z0-9_]+", name) or not re.fullmatch(r"\d+\.\d+\.\d+", meta["version"]):
        raise ValueError(name)
    if not 0 < len(desc) <= 250:
        raise ValueError(f"Description length error in {name}")
    deps = meta["dependencies"]
    if not all(re.fullmatch(r"[A-Za-z0-9_]+-[A-Za-z0-9_]+-\d+\.\d+\.\d+", x) for x in deps):
        raise ValueError(deps)
    if len({d.rsplit("-",1)[0].lower() for d in deps}) != len(deps):
        raise ValueError("Duplicate dependencies")
    return json.dumps(dict(name=name, version_number=meta["version"], website_url=website,
                           description=desc, dependencies=deps), ensure_ascii=False, indent=2) + "\n"


def check_url(value):
    if value:
        u = urlparse(value)
        if u.scheme != 'https' or not u.hostname or u.username or u.password or u.query or u.fragment or any(x in value for x in " \r\n()"):
            raise ValueError("Provide a clean public HTTPS URL with no credentials or query string")
    return value.rstrip('/')


def build(compiled, out, website="https://github.com/Eg0rS/valheim-saga", media=""):
    website, media = check_url(website), check_url(media)
    inventory = json.loads(text(META))
    results = {}
    for key, meta in inventory.items():
        name = "Saga_" + key
        slug = name + "-" + meta["version"]
        dll_folder = meta["folder"]
        payload = {}
        for file in meta["files"]:
            src = file["src"]
            base = compiled if file["from"] == "compiled" else ROOT
            target = get_name(file["dst"])
            if not target.startswith(("BepInEx/config/", "BepInEx/plugins/", "BepInEx/patchers/")) or target in payload:
                raise ValueError(target)
            data = asset(base, src)
            if target.lower().endswith(".dll") and not (base == compiled and Path(target).name.startswith('Saga.') and data.startswith(b'MZ')):
                raise ValueError(target)
            payload[target] = data
        readme = text(ROOT/"mods"/dll_folder/"README.md").replace("[MIT](../../LICENSE)", "MIT")
        docs = {"README.md":readme, "NOTICES.md":text(ROOT/"NOTICES.md"), "LICENSE":text(ROOT/"LICENSE")}
        docs = {"README.md":readme, "NOTICES.md":text(ROOT/"NOTICES.md"), "LICENSE":text(ROOT/"LICENSE")}
        files = {**payload, **docs, "FILES.txt":"\n".join(sorted(payload)) + "\n"}
        rel = "Manual/" + slug + ".zip"
        results[rel] = archive(out/rel,files)
        icon = asset(ROOT,"media/icons/" + key + ".png")
        if icon[:8] != b'\x89PNG\r\n\x1a\n' or struct.unpack(">II",icon[16:24])!=(256,256):
            raise ValueError("Bad icon")
        if media:
            readme = "![Saga "+key+"]("+media+"/covers/"+key+".png)\n\n"+readme
        files = {**payload, "LICENSE":text(ROOT/"LICENSE"), "README.md":readme, "manifest.json":manifest(name,meta,website), "icon.png":icon,
                 "CHANGELOG.md":"# "+meta["version"]+"\n\n"+meta["changes"]+"\n"}
        rel = "Thunderstore/" + slug + ".zip"
        results[rel] = archive(out/rel,files)
    sums = "".join(v+"  "+k+"\n" for k,v in sorted(results.items()))
    (out/"SHA256SUMS.txt").write_text(sums, "utf-8", newline="\n")
    print(sums,end="")


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--compiled", type=Path, default=ROOT/"build/compiled")
    ap.add_argument("--out", type=Path, default=ROOT/"build/packages")
    ap.add_argument("--website", default="https://github.com/Eg0rS/valheim-saga", help="Optional public project URL")
    ap.add_argument("--media", default="", help="Optional HTTPS base serving the contents of media, preferably versioned")
    params = ap.parse_args()
    build(params.compiled,params.out,params.website,params.media)
