"""DoW3 unit mesh study. Plain Python 3.9+. No game, plugins or external libraries needed."""
import argparse
import hashlib
import json
import math
import re
import struct
from dataclasses import dataclass
from fnmatch import fnmatchcase
from pathlib import Path

MAGIC = b"Relic Chunky\r\n\x1a\x00" + struct.pack("<II", 4, 1)
PARENT = ("MODL", "MESH", "MGRP", "MESH")


def check(ok, msg):
    if not ok:
        raise ValueError(msg)


class Reader:
    def __init__(self, raw, start, end):
        self.raw, self.at, self.end = raw, start, end

    def take(self, length):
        p = self.at
        check(0 <= length <= self.end - p, f"out of bounds at {p}, need {length}")
        self.at += length
        return self.raw[p:self.at]

    def read(self, fmt):
        fmt = "<" + fmt
        return struct.unpack(fmt, self.take(struct.calcsize(fmt)))

    def u32(self):
        return self.read("I")[0]

    def string(self):
        return self.take(self.u32()).decode("utf-8").rstrip("\0")

    def faces(self, count):
        check(count > 0 and count % 3 == 0, f"bad index count {count} at {self.at}")
        return list(struct.iter_unpack("<3H", self.take(2 * count)))


def chunks(r, parents=(), folder=""):
    check(len(parents) < 48, "unexpected nesting depth")
    prev = None
    while r.at < r.end:
        header = r.at
        typ, tag, version, length, n = r.read("4s4sIII")
        tag = tag.decode("ascii")
        name = r.take(n).decode("utf-8").rstrip("\0")
        begin, end = r.at, r.at + length
        check(typ in (b"FOLD", b"DATA") and end <= r.end, f"invalid chunk at {header}")
        sub = Reader(r.raw, begin, end)
        if typ == b"FOLD":
            yield from chunks(sub, parents + (tag,), name)
        elif tag == "DATA" and parents in (PARENT + ("MRGM",), PARENT + ("TRIM",)):
            # The companion DATA immediately after MRFM is not a second vertex stream.
            if prev != (b"DATA", "MRFM"):
                yield sub, parents[-1], folder, version, header
        prev = (typ, tag)
        r.at = end


@dataclass
class Stream:
    meta: dict
    vertices: bytes
    parts: list
    offsets: dict

    def vertex(self, i):
        p = i * self.meta["stride"]
        off = self.offsets
        xyz = struct.unpack_from("<3f", self.vertices, p + off[0])
        # In these samples the stored normal is B,G,R,pad. Normalize for display.
        b, g, r, _ = struct.unpack_from("4B", self.vertices, p + off[3])
        normal = (2*r-255, 2*g-255, 2*b-255)
        length = math.sqrt(sum(x*x for x in normal))
        uv = [struct.unpack_from("<2f", self.vertices, p + off[k]) for k in (8, 9, 10) if k in off]
        skin = []
        if 1 in off:
            ids = struct.unpack_from("4B", self.vertices, p + off[1])
            a, b, c, d = struct.unpack_from("4B", self.vertices, p + off[2])
            skin = [(j, w) for j, w in zip(ids, (c, b, a, d)) if w]
        return xyz, tuple(x / length for x in normal), uv, skin


def parse_stream(r, parent, folder, version, header):
    payload = r.at
    parts = []
    if (parent, version) == ("MRGM", 8):
        flag, count = r.read("BI")
        check(flag == 0 and 1 <= count <= 128, f"unknown v8 header at {payload}")
        for _ in range(count):
            faces = r.faces(r.u32())
            r.take(13)  # per-group metadata left uninterpreted
            parts.append((r.string(), faces))
    elif (parent, version) != ("TRIM", 5):
        raise ValueError(f"unsupported {parent} v{version} at {header}")

    nfields = r.u32()
    check(1 <= nfields <= 32, f"bad declaration length at {r.at - 4}")
    layout = [r.read("3I") for _ in range(nfields)]
    count, stride = r.read("II")
    # Explicit whitelist. A type-2 field is four packed bytes here, not always a float.
    sizes = {(0, 4): 12, **{(k, 2): 4 for k in range(1, 6)},
             **{(k, 3): 8 for k in (8, 9, 10)}}
    offsets, size = {}, 0
    for attr, middle, kind in layout:
        check(attr not in offsets and middle == 4 and (attr, kind) in sizes,
              f"unknown or duplicate vertex field {(attr, middle, kind)} at {header}")
        offsets[attr] = size
        size += sizes[attr, kind]
    check(count > 0 and stride == size and {0, 3, 8} <= offsets.keys()
          and (1 in offsets) == (2 in offsets) and (10 not in offsets or 9 in offsets),
          f"unsupported layout at {header}")
    vb = r.at
    vertices = r.take(count * stride)
    if version == 5:
        first, n, primitive, repeated = r.read("4I")
        check(first == 0 and n == repeated, f"unknown v5 index header at {r.at-16}")
        parts.append((folder, r.faces(n)))
    else:
        primitive = r.u32()
    check(primitive == 3, f"unsupported primitive {primitive}")
    material = r.string()
    palette_start = r.at
    num_bones = r.u32()
    check(num_bones <= 256, f"unsupported palette size {num_bones}")
    palette = []
    for _ in range(num_bones):
        pair = r.read("24f")
        check(all(map(math.isfinite, pair)), "invalid matrix")
        palette.append(dict(name=r.string(), matrix_a=pair[:12], matrix_b=pair[12:]))
    meta = dict(version=version, parent=parent, header=header, payload=payload,
                vertex_offset=vb, vertex_count=count, stride=stride, layout=layout,
                material=material, palette_offset=palette_start, palette=palette,
                unparsed_tail_offset=r.at, unparsed_tail_size=r.end-r.at)
    stream = Stream(meta, vertices, parts, offsets)
    for name, faces in parts:
        check(name and max(map(max, faces)) < count, f"invalid group or indices at {header}")
    for i in range(count):
        pos, _, uvs, skin = stream.vertex(i)
        check(all(map(math.isfinite, pos)) and all(all(map(math.isfinite, uv)) for uv in uvs),
              f"non-finite attribute at vertex {i}")
        if 1 in offsets:
            check(sum(w for j, w in skin) == 255 and all(j < num_bones for j, w in skin),
                  f"invalid skin at vertex {i} of stream {header}")
    return stream


def read_rgm(path):
    raw = Path(path).read_bytes()
    check(raw.startswith(MAGIC), f"{path}: expected Relic Chunky 4.1")
    streams = []
    try:
        for args in chunks(Reader(raw, 24, len(raw))):
            streams.append(parse_stream(*args))
    except ValueError as e:
        raise ValueError(f"{path}: {e}") from e
    return hashlib.sha256(raw).hexdigest(), streams



def select(paths, patterns):
    groups = []
    for path in paths:
        sha, streams = read_rgm(path)
        print(path.name, sha[:12])
        if not streams:
            print("  No supported mesh chunks. Check armour and weapon files.")
        for stream in streams:
            m = stream.meta
            for name, faces in stream.parts:
                if patterns and not any(fnmatchcase(name, x) for x in patterns):
                    continue
                indices = sorted({i for f in faces for i in f})
                print(f"  v{m['version']}  header={m['header']}  stride={m['stride']}  "
                      f"used={len(indices)}/{m['vertex_count']}  tris={len(faces)}  {name}")
                groups.append((path.name, sha, stream, name, faces, indices))
    print(f"Selected {len(groups)} groups, {sum(len(g[4]) for g in groups)} triangles")
    return groups


def compact(stream, faces, indices, base=0):
    ids = {i: j for j, i in enumerate(indices, base)}
    # Both target coordinate transforms include one reflection. Reverse winding once.
    return [stream.vertex(i) for i in indices], [(ids[c], ids[b], ids[a]) for a, b, c in faces]


def label(s):
    return re.sub(r"[^A-Za-z0-9_.-]", "_", s)


def export_obj(folder, groups):
    check(groups, "no selected groups to export")
    folder.mkdir(parents=True, exist_ok=False)
    data = dict(axes="(-x, y, z)", uv="(u, 1-v)", streams=[], objects=[])
    seen = {}
    base = 1
    with (folder / "scene.obj").open("w", encoding="ascii") as obj, \
         (folder / "scene.mtl").open("w", encoding="ascii") as mtl:
        obj.write("# DoW3 unit study | Y up | display normals | UV0\nmtllib scene.mtl\n")
        for seq, (file, sha, stream, name, faces, indices) in enumerate(groups, 1):
            if id(stream) not in seen:
                seen[id(stream)] = len(data["streams"])
                data["streams"].append(dict(file=file, sha256=sha, **stream.meta))
            tag = f"{seq:03}_{label(name)}"
            slot = f"m{seq:03}_{label(stream.meta['material'])}"
            mtl.write(f"newmtl {slot}\nKd 0.65 0.65 0.65\n\n")
            obj.write(f"o {tag}\n")
            vertices, triangles = compact(stream, faces, indices, base)
            for (x, y, z), _, _, _ in vertices:
                obj.write(f"v {-x:.9g} {y:.9g} {z:.9g}\n")
            for _, _, uvs, _ in vertices:
                u, v = uvs[0]
                obj.write(f"vt {u:.9g} {1-v:.12g}\n")
            for _, (x, y, z), _, _ in vertices:
                obj.write(f"vn {-x:.9g} {y:.9g} {z:.9g}\n")
            obj.write(f"usemtl {slot}\n")
            for a, b, c in triangles:
                obj.write(f"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}\n")
            data["objects"].append(dict(obj=tag, group=name, stream=seen[id(stream)],
                                        triangles=len(faces), obj_first_vertex=base,
                                        source_vertex_ids=indices))
            base += len(vertices)
    (folder / "scene.json").write_text(json.dumps(data, ensure_ascii=False, indent=2), "utf8")


def arguments(argv, blender=False):
    ap = argparse.ArgumentParser(description="Inspect DoW3 MRGM v8 / TRIM v5 unit meshes")
    ap.add_argument("files", type=Path, nargs="+", help="unpacked RGM files")
    ap.add_argument("-g", "--group", action="append", help="group name or glob, may repeat")
    ap.add_argument("-o", "--out", type=Path, required=blender,
                    help="new .blend file" if blender else "new output folder (omit for list only)")
    return ap.parse_args(argv)


if __name__ == "__main__":
    args = arguments(None)
    try:
        groups = select(args.files, args.group)
        if args.out:
            export_obj(args.out, groups)
    except (ValueError, OSError) as exc:
        raise SystemExit(str(exc))

