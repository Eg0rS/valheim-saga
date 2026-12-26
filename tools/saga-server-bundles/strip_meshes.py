"""Experimental `light` profile: empties render-only meshes before Unity ever loads them.

Records are shortened inside their original slots, so no other object moves: the object table keeps the offset and gets
the new byte size, and the freed tail becomes zeros. A mesh is emptied only if it is not CPU-readable and nothing except
renderers, mesh filters and the bundle's preload table refers to it.
"""
import io
import struct

import numpy as np

from unityfs import need

# Objects whose reference to a mesh matters only for drawing.
VISUAL = {"MeshFilter", "SkinnedMeshRenderer", "AssetBundle", "ParticleSystemRenderer", "Mesh"}
MIN_SAVING = 4096


def references(raw, wanted):
    """Subset of sorted int64 `wanted` found in `raw` at any 4-byte aligned position."""
    found = set()
    for shift in (0, 4):
        usable = (len(raw) - shift) // 8 * 8
        if usable > 0:
            view = np.frombuffer(raw, dtype="<i8", count=usable // 8, offset=shift)
            at = np.searchsorted(wanted, view)
            at[at == len(wanted)] = 0
            found.update(view[wanted[at] == view].tolist())
    return found


def table_entry(sheet, item):
    """Bytes of the object's row in the serialized file's object table."""
    start = item.byte_start - sheet.header.data_offset
    if sheet.header.version >= 22:
        return struct.pack("<qqIi", item.path_id, start, item.byte_size, item.type_id), 16
    return struct.pack("<qIIi", item.path_id, start, item.byte_size, item.type_id), 12


def empty_mesh(tree):
    """Bounds, bind poses and bone names stay: culling, ragdolls and size lookups read them."""
    tree["m_SubMeshes"] = []
    tree["m_IndexBuffer"] = [] if isinstance(tree["m_IndexBuffer"], list) else b""
    vertex = tree["m_VertexData"]
    vertex["m_VertexCount"] = 0
    vertex["m_DataSize"] = b""
    for channel in vertex["m_Channels"]:
        channel["dimension"] = 0
    shapes = tree.get("m_Shapes")
    if shapes:
        shapes["vertices"], shapes["shapes"], shapes["channels"], shapes["fullWeights"] = [], [], [], []
    if tree.get("m_StreamData"):
        tree["m_StreamData"].update(offset=0, size=0, path="")
    return tree


def plan(bundle):
    import UnityPy
    from UnityPy.streams import EndianBinaryWriter
    from UnityPy.helpers.TypeTreeHelper import write_typetree

    sheets = [n for n in bundle.nodes if n[2] & 4]
    if len(sheets) != 1:
        return [], ""
    node_at, node_size = sheets[0][0], sheets[0][1]
    raw = bytearray()
    for piece in bundle.data():
        raw += piece
        if len(raw) >= node_at + node_size:
            break
    raw = bytes(raw[node_at:node_at + node_size])
    sheet = UnityPy.load(io.BytesIO(raw)).file
    need(sheet.header.endian == "<", "Big-endian serialized file")
    items = {o.path_id: o for o in sheet.objects.values()}
    meshes = {i for i, o in items.items() if o.type.name == "Mesh"}
    if not meshes:
        return [], ""
    wanted = np.array(sorted(meshes), dtype="<i8")

    keep, colliders, filters = set(), set(), []
    for item in items.values():
        kind = item.type.name
        data = raw[item.byte_start:item.byte_start + item.byte_size]
        if kind == "AssetBundle":
            # Meshes published by name can be requested from code.
            for _, entry in item.read_typetree()["m_Container"]:
                keep.add(entry["asset"]["m_PathID"])
        elif kind not in VISUAL:
            keep |= references(data, wanted)
        if kind == "MeshCollider":
            colliders.add(struct.unpack_from("<iq", data)[1])
        elif kind == "MeshFilter":
            filters.append((struct.unpack_from("<iq", data)[1], data))
    # A collider with an empty mesh field may be filled from the neighbouring filter at runtime.
    for owner, data in filters:
        if owner in colliders:
            keep |= references(data, wanted)

    metadata = raw[:sheet.header.data_offset]
    patches, saved, emptied = [], 0, 0
    for path_id in sorted(meshes - keep):
        item = items[path_id]
        tree = item.read_typetree()
        # Compressed geometry lives in m_CompressedMesh and is rebuilt on load.
        if tree["m_IsReadable"] or tree.get("m_MeshCompression"):
            continue
        streamed = tree.get("m_StreamData", {}).get("size", 0)
        name, bounds = tree["m_Name"], tree["m_LocalAABB"]
        writer = EndianBinaryWriter(endian="<")
        write_typetree(empty_mesh(tree), item._get_typetree_node(), writer, sheet)
        record = writer.bytes
        if item.byte_size - len(record) + streamed < MIN_SAVING:
            continue
        row, size_at = table_entry(sheet, item)
        at = metadata.find(row)
        need(at > 0 and metadata.find(row, at + 1) < 0, f"Object table row of {name}")
        patches.append((node_at + at + size_at, struct.pack("<I", len(record))))
        patches.append((node_at + item.byte_start, record + bytes(item.byte_size - len(record))))
        saved += item.byte_size - len(record) + streamed
        emptied += 1
        need(bounds is not None, name)
    return patches, f"meshes={len(meshes)} emptied={emptied} mib={saved / (1 << 20):.1f}" if emptied else ""
