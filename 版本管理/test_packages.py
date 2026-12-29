"""Offline checks for the catalogue, links, kit contents and downloader. No game required."""
import copy
import json
from pathlib import Path
import posixpath
import re
import shutil
import subprocess
import tempfile
import unittest
from urllib.parse import unquote
import zipfile

from catalog import INDEX, generate, newest, pages, run
from devkit import ROOT, HERE, encoded, git, paths, sha
from verify import verify

INDEX_DATA = json.loads(INDEX.read_bytes())


class PackageTests(unittest.TestCase):
    def test_catalogue_and_pages(self):
        run()
        self.assertEqual(INDEX_DATA["stable"], INDEX_DATA["packages"][0]["version"])
        for r in INDEX_DATA["archived"]:
            self.assertNotIn(r["version"], [p["version"] for p in INDEX_DATA["packages"]])
            self.assertNotIn("coop-v" + r["version"] + "/", (ROOT / "README.md").read_text("utf8"))

    def test_wrong_channel_or_tag(self):
        order = ["1.1.0-rc.2", "1.1.0-rc.10", "1.1.0", "1.10.0"]
        self.assertEqual(sorted(reversed(order), key=lambda v: newest({"released": "2026-12-29", "version": v})), order)
        for bad in ("main", "../1.0.0", "1.1", "0.1.0-rc.0", "1.0.0\n", "1.0.0-rc"):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                paths(bad)
        for key in ("url", "sha256", "root", "tag"):
            index = copy.deepcopy(INDEX_DATA)
            index["packages"][0]["play"][key] = "other"
            with self.subTest(field=key), self.assertRaises(ValueError):
                generate(index, False)

    def test_dev_checksum(self):
        with tempfile.TemporaryDirectory() as td:
            top = Path(td)
            m = {"kind": "dev", "schema": 1, "tag": "dev-v1.0.0", "version": "1.0.0",
                 "playTag": "coop-v1.0.0", "files": {"src.cs": sha(b"ok")}}
            (top / "DEVKIT.json").write_bytes(encoded(m))
            src = top / "src.cs"
            src.write_bytes(b"ok")
            self.assertEqual(verify(top, sha(encoded(m))), m)
            with self.assertRaises(ValueError):
                verify(top, "0" * 64)
            (top / "old.dll").write_bytes(b"unexpected")
            with self.assertRaises(ValueError):
                verify(top)
            (top / "old.dll").unlink()
            src.write_bytes(b"changed")
            with self.assertRaises(ValueError):
                verify(top)
            src.unlink()
            with self.assertRaises(ValueError):
                verify(top)

    def test_local_links(self):
        # ls-files includes files outside sparse checkout.
        files = set(git("ls-files", "-z", "--cached", "--others", "--exclude-standard").decode().split("\0"))
        folders = {parent.as_posix() for f in files for parent in Path(f).parents}
        docs = list(pages(INDEX_DATA)) + ["历史版本.md", "开发包/编译辅助/README.md",
                                          "maps/README.md", "assets/README.md", "releases/README.md"]
        for path in docs:
            for link in re.findall(r"\]\(([^)]+)\)", (ROOT / path).read_text("utf8")):
                href = unquote(link.split("#", 1)[0])
                if not href or "://" in href:
                    continue
                dest = posixpath.normpath(posixpath.join(posixpath.dirname(path), href))
                self.assertTrue(dest in files or dest in folders, f"{path}: {href}")

    @unittest.skipUnless(shutil.which("pwsh"), "requires PowerShell 7")
    def test_offline_downloads(self):
        # Tiny local fixtures, all archives inert. Never install anything.
        with tempfile.TemporaryDirectory() as td:
            base = Path(td)
            (base / HERE.name).mkdir()
            shutil.copyfile(ROOT / "Get-DoW4.ps1", base / "Get-DoW4.ps1")
            index = copy.deepcopy(INDEX_DATA)
            r = index["packages"][0]
            dev, play = r["dev"], r["play"]
            meta = {"schema": 1, "kind": "dev", "project": index["project"], "tag": dev["tag"],
                    "releaseCommit": dev["releaseCommit"], "version": r["version"],
                    "playTag": play["tag"], "playSha256": play["sha256"], "files": {"code.cs": sha(b"ok")}}
            dev["files"] = 2
            dev["manifestSha256"] = sha(encoded(meta))
            (base / HERE.name / INDEX.name).write_bytes(encoded(index))
            for name, extra in {"ok": {}, "changed": {"code.cs": b"bad"},
                                "mixed": {"another.dll": b"old"}, "wrong-root": {},
                                "escape": {"../foreign.txt": b"bad"}}.items():
                with zipfile.ZipFile(base / (name + ".zip"), "w") as z:
                    root = dev["root"] if name != "wrong-root" else "WrongVersion"
                    for path, data in {"DEVKIT.json": encoded(meta), "code.cs": b"ok", **extra}.items():
                        z.writestr(root + "/" + path, data)
            commands = r"""
$ErrorActionPreference = 'Stop'
$source = Join-Path $PWD 'Get-DoW4.ps1'
$out = Join-Path $PWD 'out'
function Assert-Rejected([string]$Id, [scriptblock]$Action) {
    try { & $Action | Out-Null } catch { Write-Output "PASS rejected $Id"; return }
    throw "Accepted $Id"
}
$rows = @(& $source -List)
if ($rows[0].Channel -cne 'stable') {throw 'Incorrect default'}
foreach ($bad in 'changed','mixed','wrong-root','escape') {
    Assert-Rejected $bad { & $source -Kind Dev -Archive ($bad+'.zip') -Destination $out }
}
Assert-Rejected wrong-kind { & $source -Archive ok.zip -Destination $out }
Assert-Rejected retired { & $source -Kind Dev -Version 1.1.0-rc.1 -Archive ok.zip -Destination $out }
Assert-Rejected unknown { & $source -Kind Dev -Version 99.99.99 -Archive ok.zip -Destination $out }
if (@(Get-ChildItem -Path $out -Recurse -Force -File).Count) { throw 'Failed download left files' }
$result = & $source -Kind Dev -Archive ok.zip -Destination $out
if ($result.version -cne $rows[0].Version -or $result.status -cne 'download_verified' -or $result.installed) {
    throw 'Invalid download result'
}
$original = Join-Path $result.package 'code.cs'
[IO.File]::WriteAllText($original, 'keep')
Assert-Rejected overwrite { & $source -Kind Dev -Archive ok.zip -Destination $out }
if ([IO.File]::ReadAllText($original) -cne 'keep') { throw 'Existing files changed' }
"""
            result = subprocess.run(["pwsh", "-NoProfile", "-NonInteractive", "-Command", commands],
                                    cwd=base, capture_output=True, encoding="utf-8", errors="replace")
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            self.assertEqual(result.stdout.count("PASS rejected"), 8)
            self.assertFalse((base / "foreign.txt").exists())


if __name__ == "__main__":
    unittest.main(verbosity=2)
