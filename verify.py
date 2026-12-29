"""Verify a freshly unpacked source kit (Python 3.9+, standard library)."""
import argparse
import hashlib
import json
from pathlib import Path


def verify(root, expected_hash=None):
    data = (root / "DEVKIT.json").read_bytes()
    if expected_hash and hashlib.sha256(data).hexdigest() != expected_hash.lower():
        raise ValueError("Wrong development manifest")
    meta = json.loads(data)
    if (meta["schema"] != 1 or meta["kind"] != "dev" or meta["tag"] != "dev-v" + meta["version"]
            or meta["playTag"] != "coop-v" + meta["version"]):
        raise ValueError("Invalid kit identifier")
    actual = {}
    for file in root.rglob("*"):
        name = file.relative_to(root).as_posix()
        if name.startswith(".git/") or name in (".git", "DEVKIT.json"):
            continue
        if file.is_symlink():
            raise ValueError("Unexpected symlink: " + name)
        if file.is_file():
            actual[name] = hashlib.sha256(file.read_bytes()).hexdigest()
    changed = sorted(n for n in actual.keys() | meta["files"].keys()
                     if actual.get(n) != meta["files"].get(n))
    if changed:
        raise ValueError(f"{len(changed)} unexpected, missing or changed files: {changed[:8]}")
    return meta


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--manifest-sha256", help="SHA-256 of DEVKIT.json from the version index")
    metadata = verify(Path(__file__).resolve().parent, p.parse_args().manifest_sha256)
    print(f"OK {metadata['tag']} / {len(metadata['files'])} files + DEVKIT.json")
