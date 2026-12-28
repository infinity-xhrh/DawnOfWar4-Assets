"""Verify the ten-unit distribution, optionally writing a new ZIP. Python 3.9+."""
import argparse
from hashlib import sha256
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

DIST = Path(__file__).resolve().parent / "dist"
SUMS = "SHA256SUMS.txt"
EXPECTED = "df9ae20b5a76a1187437e2a3da6958ae56ac9a37f2edf35599837dfa5655a006"


def digest(data):
    return sha256(data).hexdigest()


def verify():
    manifest = (DIST / SUMS).read_bytes()
    if digest(manifest) != EXPECTED:
        raise ValueError("Wrong B1 checksum list")
    files = {SUMS: EXPECTED}
    for line in manifest.decode("utf-8-sig").splitlines():
        checksum, name = line.split("  ", 1)
        files[name] = checksum
    actual = {f.relative_to(DIST).as_posix() for f in DIST.rglob("*") if f.is_file()}
    if len(files) != 54 or files.keys() != actual:
        raise ValueError(f"Incomplete or modified dist directory: {sorted(actual ^ files.keys())}")
    for name, checksum in files.items():
        if digest((DIST / name).read_bytes()) != checksum:
            raise ValueError(f"SHA-256 mismatch: {name}")
    print("OK 54/54")
    return files


def pack(path, files):
    if path.suffix.lower() != ".zip" or DIST in path.resolve().parents:
        raise ValueError("Choose a new ZIP path outside dist")
    with ZipFile(path, "x", ZIP_DEFLATED, compresslevel=6) as archive:
        for name in sorted(files):
            entry = ZipInfo(name, (2026, 12, 28, 12, 0, 0))
            entry.create_system = 0
            entry.external_attr = 32
            archive.writestr(entry, (DIST / name).read_bytes(), ZIP_DEFLATED, 6)
    with ZipFile(path) as archive:
        if sorted(archive.namelist()) != sorted(files):
            raise ValueError("Unexpected archive entries")
        for name, checksum in files.items():
            if digest(archive.read(name)) != checksum:
                raise ValueError(f"Archive verification failed: {name}")
    print(digest(path.read_bytes()), path)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--check", action="store_true", help="only verify dist")
    cli.add_argument("--output", type=Path, default=Path("DoW4-Units-Balance-20261228.zip"))
    args = cli.parse_args()
    verified = verify()
    if not args.check:
        pack(args.output, verified)
