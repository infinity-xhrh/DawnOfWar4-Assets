"""Build an offline viewer from the published models and authored motion only."""
from pathlib import Path
import base64
import json
import struct

here = Path(__file__).resolve().parent
root = here.parents[1]
models = root / "assets/Primarchs"
motion = models / "Motion"
assets = root / "maps/PrimarchTrial/source/assets"


def read(path):
    return path.read_text(encoding="utf-8-sig")


def encode(path):
    return base64.b64encode(path.read_bytes()).decode("ascii")


def build():
    data = {
        "still": encode(models / "Previews/三位原体-并排头像.png"),
        "skills": json.loads(read(here / "techniques.json")),
        "cards": {},
        "banners": {},
    }
    profiles = json.loads(read(motion / "profiles.json"))
    for key, bones in zip("GSK", (19, 27, 20)):
        mesh = assets / (key + ".p4m")
        pose = motion / (key + ".pose")
        with mesh.open("rb") as stream:
            if stream.read(5) != b"P4M4" + key.encode("ascii"):
                raise ValueError("Unexpected mesh " + str(mesh))
        with pose.open("rb") as stream:
            if stream.read(4) != struct.pack("<I", 636) or pose.stat().st_size != 4 + 636 * bones * 28:
                raise ValueError("Unexpected animation " + str(pose))
        if len(profiles[key]) != 8 or len(data["skills"][key]) != 3:
            raise ValueError("Incomplete motion set " + key)
        data[key] = {
            "file": encode(mesh),
            "pose": encode(pose),
            "profiles": profiles[key],
            "sockets": json.loads(read(motion / (key + ".sockets.json"))),
        }
        data["cards"][key] = encode(assets / (key + ".card.png"))
        data["banners"][key] = encode(assets / (key + ".panel.png"))
    page = read(here / "gallery.html")
    script = read(here / "gallery.js")
    payload = json.dumps(data, ensure_ascii=False, separators=(",", ":"), allow_nan=False).replace("<", "\\u003c")
    if page.count("__CONTENT__") != 1 or page.count("__CODE__") != 1 or "</script" in script.lower():
        raise ValueError("Invalid viewer template")
    return page.replace("__CODE__", script).replace("__CONTENT__", payload)


if __name__ == "__main__":
    output = root / ".build/Primarchs-1.4.0.html"
    rendered = build().encode("utf-8")
    output.parent.mkdir(parents=True, exist_ok=True)
    if output.exists() and output.read_bytes() != rendered:
        raise SystemExit("A different file already exists. Rename it before rebuilding: " + str(output))
    if not output.exists():
        with output.open("xb") as handle:
            handle.write(rendered)
    print(output)
