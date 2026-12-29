"""Build a reproducible, source-only tree from an existing, immutable coop tag.

No working-copy files from game or dist are copied. This creates local objects and
a new local tag only when --create is requested. It never pushes or installs.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
REPO = "infinity-xhrh/DawnOfWar4-Assets"
URL = "https://github.com/" + REPO
COOP = "联机专用"
VERSION = re.compile(r"(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){2}(?:-rc\.[1-9][0-9]*)?")
B1 = "plugins/Units-Balance-20261228"
COMMON = [
    ".gitattributes", ".gitignore",
    f"{B1}/src", f"{B1}/Build.ps1", f"{B1}/dist/checks.json",
    "plugins/DoW4CustomMaps/src", "plugins/DoW4CustomMaps/dist/DoW4CustomMaps/LICENSE",
    "maps/OathGuard/source", "maps/TrinityGuard/source", "maps/TrinityGuard/房主改表/kit",
    "maps/PrimarchTrial/source", "PerfPack/build.ps1", "PerfPack/build-vfx.ps1",
    "PerfPack/src", "PerfPack/tests", "PerfPack/vfx",
]
F2 = ["plugins/F2SelectAll/src", "plugins/F2SelectAll/tests", "plugins/F2SelectAll/Build.ps1"]
# Allow only these formats under the reviewed source roots. The two dist
# exceptions above are a compile-time JSON dependency and the map loader licence.
FORMATS = {".cs", ".csproj", ".props", ".config", ".json", ".py", ".ps1", ".txt",
           ".md", ".csv", ".mjs", ".in", ".png", ".p4m", ".bc7", ".bin"}
EXACT = {".gitattributes", ".gitignore", "plugins/DoW4CustomMaps/dist/DoW4CustomMaps/LICENSE"}


def check(ok, message):
    if not ok:
        raise ValueError(message)


def git(*args, data=None):
    return subprocess.run(["git", *args], cwd=ROOT, input=data, stdout=subprocess.PIPE,
                          check=True).stdout


def rev(name):
    return git("rev-parse", "--verify", name + "^{commit}").decode().strip()


def sha(data):
    return hashlib.sha256(data).hexdigest()


def encoded(obj):
    return (json.dumps(obj, ensure_ascii=False, indent=2) + "\n").encode()


def paths(v):
    check(VERSION.fullmatch(v), "Expected x.y.z or x.y.z-rc.N")
    rc = "-rc." in v
    folder = f"{COOP}/{'candidates' if rc else 'versions'}/{v}"
    return folder, (folder if rc else COOP) + "/src"


def tree_files(commit, requested):
    records = git("ls-tree", "-r", "-z", commit, "--", *requested)
    files = {}
    for row in records.split(b"\0"):
        if not row:
            continue
        meta, name = row.decode().split("\t", 1)
        mode, kind, oid = meta.split()
        check(kind == "blob" and mode in ("100644", "100755"), name)
        check(name in EXACT or PurePosixPath(name).suffix.lower() in FORMATS, name)
        check("\\" not in name and ":" not in name and "\n" not in name, name)
        files[name] = (mode, oid)
    for prefix in requested:
        check(prefix == "." or any(n == prefix or n.startswith(prefix + "/") for n in files),
              "Missing source input " + prefix)
    return files


def blobs(oids):
    # One process for the entire set. Partial clones should prefetch these
    # objects in one batch rather than making one request for every file.
    unique = sorted(set(oids))
    missing = missing_blobs(unique)
    if missing:
        git("fetch", "--no-tags", "--no-write-fetch-head", "--no-recurse-submodules",
            "--filter=blob:none", "origin", "--stdin",
            data=("\n".join(missing) + "\n").encode())
    packed = git("cat-file", "--batch", data=("\n".join(unique) + "\n").encode())
    out, pos = {}, 0
    for oid in unique:
        end = packed.index(b"\n", pos)
        key, kind, n = packed[pos:end].decode().split()
        check(key == oid and kind == "blob", oid)
        pos = end + 1
        out[oid] = packed[pos:pos + int(n)]
        pos += int(n) + 1
    check(pos == len(packed), "Unexpected Git batch response")
    return out


def missing_blobs(wanted):
    # rev-list --missing=print does not trigger a partial-clone lazy fetch.
    if git("rev-parse", "--is-shallow-repository").strip() == b"true":
        return []
    partial = subprocess.run(["git", "config", "--get", "remote.origin.promisor"],
                             cwd=ROOT, stdout=subprocess.PIPE).stdout.strip()
    if partial != b"true":
        return []
    absent = {line[1:].decode() for line in
              git("rev-list", "--objects", "--all", "--missing=print").splitlines()
              if line.startswith(b"?")}
    return sorted(absent.intersection(wanted))


def write_tree(files):
    # Reuse the original blob IDs. The parentless dev snapshot has no dependency
    # on a previous kit, no old binaries in its history and no second ZIP in main.
    dirs, lines = {}, []
    for name, spec in files.items():
        first, sep, rest = name.partition("/")
        if sep:
            dirs.setdefault(first, {})[rest] = spec
        else:
            mode, oid = spec
            lines.append(f"{mode} blob {oid}\t{first}\0")
    for folder, batch in sorted(dirs.items()):
        lines.append(f"040000 tree {write_tree(batch)}\t{folder}\0")
    return git("mktree", "-z", data="".join(lines).encode()).decode().strip()


def read_release(v):
    folder, src = paths(v)
    rc = "-rc." in v
    base = ROOT / folder
    raw = (base / "release.json").read_bytes()
    record = json.loads(raw)
    manifest_data = (base / "manifest.json").read_bytes()
    manifest = json.loads(manifest_data)
    lock = json.loads((ROOT / src / "sources.lock.json").read_bytes())
    expected_tag = "coop-v" + v
    slug = "DoW4-Coop-v" + v + "-win-x64"
    package = record["archive"]
    check(record["schema"] == 1 and record["project"] == lock["repository"] == REPO, v)
    check(record["version"] == manifest["version"] == lock["version"] == v, v)
    check(record["tag"] == manifest["tag"] == expected_tag, v + " tag")
    check(record["channel"] == ("candidate" if rc else "stable") and
          record.get("prerelease", False) is rc, v + " channel")
    check(manifest["gameBuild"] == record["game"]["build"] == lock["game"], v + " game")
    check(manifest["source"] == lock["source"] == record.get("sourceCommit", lock["source"]),
          v + " source")
    check(record["manifest"]["sha256"] == sha(manifest_data), v + " manifest hash")
    check(manifest["expectedCode"] == record["expectedCode"] == record["verifiedWhen"]["code"]
          and re.fullmatch("[0-9A-F]{64}", record["expectedCode"]), v + " code")
    check(len(manifest["maps"]) == record["scope"]["maps"] == record["verifiedWhen"]["mapsPassed"]
          and len(manifest["versions"]) == record["scope"]["dlls"], v + " scope")
    check(package["name"] == slug + ".zip" and package["root"] == slug
          and package["url"] == f"{URL}/releases/download/{expected_tag}/{slug}.zip"
          and package["bytes"] > 0 and re.fullmatch("[a-f0-9]{64}", package["sha256"]), v + " ZIP")
    check((base / "SHA256SUMS.txt").read_text().strip() ==
          package["sha256"] + "  " + package["name"], v + " SHA256SUMS")
    return record, lock


def kit_readme(meta):
    v = meta["version"]
    src = meta["buildDirectory"]
    guide = f"[整合包构建说明]({src}/README.md)"
    extra = ""
    if "-rc." in v:
        extra = """
## 这一版的联测改动

从 [HuaCoop](plugins/HuaCoop/README.md) 构建候选程序集，随后按本版构建说明传入 `--compiled`。
围城的基线配方仅供重建。骑士模型测试若需要 `--units`，请指向从已核验同版玩家包
`data/payload.zip` 解出的 `BepInEx/plugins`，无需安装。请把资源、编译输出和缓存放在源码目录以外。
"""
    return f"""# 战争黎明 IV · 开发包 {v}

**仅供开发**　Steam {meta['gameBuild']} · [对应游玩包]({URL}/releases/tag/{meta['playTag']}) · [分发说明]({URL}/tree/main/开发包)

基于 [`{meta['playTag']}`]({URL}/tree/{meta['releaseCommit']}) 提取。这里有本版源码、构建输入、必要美术资源、测试和依赖锁。没有安装器成品、游戏本体、玩家配置或编译后的 DLL。请在游戏目录外工作。

1. 初次解压后运行 `python -B verify.py` 核对本地文件。若用 Git 克隆，请先从此标签新建自己的工作分支。
2. {guide} 中列出了工具链与外部依赖。构建脚本的入口为 `{src}/build.py`，按 `sources.lock.json` 获取固定输入。接口由本机同版 Steam 游戏生成。
3. 十单位基础代码在 [B1](plugins/Units-Balance-20261228/src/)，其 Build.ps1 需要 `-BepInEx`。另见 [地图加载器](plugins/DoW4CustomMaps/src/)、[F2](plugins/F2SelectAll/src/)、[画面插件](PerfPack/)、[守城](maps/OathGuard/source/)、[围城](maps/TrinityGuard/source/)、[试兵场](maps/PrimarchTrial/source/)。
{extra}
[DEVKIT.json](DEVKIT.json) 记录各输入提交、游玩 ZIP 摘要与逐文件 SHA-256。原始模块说明中涉及的独立下载、预览、旧版和完整工程可在[对应发行提交]({URL}/tree/{meta['releaseCommit']})查看。
要与其他开发者协作，请在主仓库的开发分支提交修改，避免把精简快照整体合并回 main。
""".encode()


def contents(v):
    record, lock = read_release(v)
    folder, src = paths(v)
    tag = record["tag"]
    commit = rev("refs/tags/" + tag)
    rc = "-rc." in v
    roots = COMMON + [folder]
    if rc:
        roots += ["plugins/HuaCoop", COOP + "/src/map-recipes.json"]
    else:
        roots += [src, COOP + "/安装指南.md", COOP + "/AI-INSTALL.md"]
    files = tree_files(commit, roots)
    f2url = lock["inputs"]["f2/F2SelectAll.dll"]["url"]
    match = re.fullmatch(r"https://raw\.githubusercontent\.com/" + re.escape(REPO) +
                         r"/([0-9a-f]{40})/plugins/F2SelectAll/dist/BepInEx/plugins/F2SelectAll/F2SelectAll\.dll", f2url)
    check(match, "The F2 source must be pinned to the corresponding input commit")
    f2 = match[1]
    files.update(tree_files(f2, F2))
    check(len(files) == len({p.casefold() for p in files}), "Case collision")
    payload = blobs(oid for mode, oid in files.values())
    data = {name: payload[oid] for name, (mode, oid) in files.items()}
    for name in (folder + "/release.json", folder + "/manifest.json", folder + "/SHA256SUMS.txt",
                 src + "/sources.lock.json"):
        check((ROOT / name).read_bytes() == data[name], "Local release differs from tag: " + name)
    for rsp in [n for n in data if n.endswith(".rsp.in")]:
        for suffix in re.findall(r'^-resource:"\{src\}/([^"]+)"', data[rsp].decode("utf-8-sig"), re.M):
            check((PurePosixPath(rsp).parent / suffix).as_posix() in data, "Missing resource " + suffix)
    meta = {"schema": 1, "kind": "dev", "project": REPO, "version": v, "tag": "dev-v" + v,
            "playTag": tag, "releaseCommit": commit, "gameBuild": lock["game"],
            "playSha256": record["archive"]["sha256"], "buildDirectory": src,
            "sourceCommit": lock["source"], "unitsCommit": lock["unitsSource"], "f2Commit": f2}
    data["README.md"] = kit_readme(meta)
    data["verify.py"] = (HERE / "verify.py").read_bytes()
    meta["files"] = {name: sha(b) for name, b in sorted(data.items())}
    data["DEVKIT.json"] = encoded(meta)
    return files, data, meta


def prepare(v, create=False):
    record, _ = read_release(v)
    pointer = "CANDIDATE.json" if "-rc." in v else "LATEST.json"
    check(json.loads((ROOT / COOP / pointer).read_bytes()) == record, "Not an active player version")
    files, data, meta = contents(v)
    for name in ("README.md", "verify.py", "DEVKIT.json"):
        files[name] = ("100644", git("hash-object", "-w", "--stdin", data=data[name]).decode().strip())
    ref = "refs/tags/" + meta["tag"]
    exists = bool(git("tag", "-l", meta["tag"]).strip())
    if exists:
        current = tree_files(rev(ref), ["."])
        check(current == files, f"{ref} exists and differs. Never move a published tag.")
    else:
        check(create, "Missing local tag " + ref)
        tree = write_tree(files)
        oid = git("commit-tree", tree, "-m",
                  f"开发包 {v} · 对应 {meta['playTag']} ({meta['releaseCommit'][:12]})").decode().strip()
        git("update-ref", ref, oid, "0" * 40)
    print(f"{meta['tag']} {rev(ref)} | {len(data)} files | {sum(map(len, data.values()))} bytes")
    print("DEVKIT.json SHA-256", sha(data["DEVKIT.json"]))


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("version")
    ap.add_argument("--create", action="store_true", help="create a missing local development tag")
    args = ap.parse_args()
    prepare(args.version, args.create)
