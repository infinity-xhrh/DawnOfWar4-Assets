"""Render the two active package pairs and check published inputs. No network by default."""
from __future__ import annotations

import argparse
import json
import re

from devkit import (COOP, HERE, REPO, ROOT, URL, VERSION, check, encoded,
                    git, paths, prepare, read_release, rev, sha)

INDEX = HERE / "index.json"
START, END = "<!-- packages:begin -->", "<!-- packages:end -->"


def newest(row):
    base, _, rc = row["version"].partition("-rc.")
    return row["released"], tuple(map(int, base.split("."))), not rc, int(rc or 0)


def channels():
    active = {}
    for role, pointer in (("stable", "LATEST.json"), ("candidate", "CANDIDATE.json")):
        path = ROOT / COOP / pointer
        if role == "candidate" and not path.exists():
            continue
        raw = path.read_bytes()
        record = json.loads(raw)
        version = record["version"]
        folder, _ = paths(version)
        check(record["channel"] == role and (ROOT / folder / "release.json").read_bytes() == raw,
              f"{pointer} must exactly match {folder}/release.json")
        active[role] = version
    return active


def development(v):
    prepare(v)
    ref = "refs/tags/dev-v" + v
    raw = git("show", ref + ":DEVKIT.json")
    data = json.loads(raw)
    return {"commit": rev(ref), "releaseCommit": data["releaseCommit"],
            "manifestSha256": sha(raw), "files": len(data["files"]) + 1}


def snapshot(v, tag_info):
    r, lock = read_release(v)
    folder, _ = paths(v)
    dev = "dev-v" + v
    for field in ("commit", "releaseCommit", "manifestSha256"):
        length = 64 if field == "manifestSha256" else 40
        check(re.fullmatch("[0-9a-f]{%d}" % length, tag_info[field]), field)
    check(tag_info["files"] > 0, "No source files")
    return {
        "version": v, "channel": r["channel"], "released": r["released"],
        "gameBuild": lock["game"], "maps": r["scope"]["maps"], "units": r["scope"]["units"],
        "record": folder + "/release.json", "expectedCode": r["expectedCode"],
        "play": {"tag": r["tag"], **r["archive"],
                 "installerSha256": r["installer"]["sha256"], "manifestSha256": r["manifest"]["sha256"]},
        "dev": {"tag": dev, "name": "DoW4-Dev-v" + v + "-src.zip",
                "url": f"{URL}/archive/refs/tags/{dev}.zip", "root": "DawnOfWar4-Assets-" + dev,
                **{k: tag_info[k] for k in ("commit", "releaseCommit", "manifestSha256", "files")}},
    }


def generate(previous, use_tags):
    current = channels()
    check(len(set(current.values())) == len(current), "Two channels claim the same version")
    old = {r["version"]: r for r in previous.get("packages", [])}
    pairs = []
    for v in current.values():
        if use_tags:
            info = development(v)
        else:
            check(v in old, f"Missing {v} in index. Prepare dev tags then run catalog.py --write")
            info = old[v]["dev"]
        pair = snapshot(v, info)
        if v in old:
            check(old[v] == pair, f"Version {v} changed. Publish a new version instead.")
        pairs.append(pair)
    archive = []
    for group in ("versions", "candidates"):
        for record in sorted((ROOT / COOP / group).glob("*/release.json")):
            v = record.parent.name
            if v in current.values():
                continue
            check(VERSION.fullmatch(v) and paths(v)[0] == record.parent.relative_to(ROOT).as_posix(),
                  "Invalid archive " + v)
            info = json.loads(record.read_bytes())
            check(info["version"] == v and info["tag"] == "coop-v" + v, "Archive mismatch " + v)
            archive.append({"version": v, "released": info["released"],
                            "record": record.relative_to(ROOT).as_posix()})
    keep = set(current.values()) | {a["version"] for a in archive}
    check((set(old) | {a["version"] for a in previous.get("archived", [])}) <= keep,
          "An existing release disappeared. Keep all fixed release records.")
    return {"schema": 1, "project": REPO, **current, "packages": pairs,
            "archived": sorted(archive, key=newest, reverse=True)}


def module_table(pairs):
    links, modules = [], []
    for pair in pairs:
        path = paths(pair["version"])[0] + "/manifest.json"
        links.append(f"[{pair['version']}](../{path})")
        modules.append(json.loads((ROOT / path).read_bytes())["versions"])
    rows = ["| 模块 | " + " | ".join(links) + " |", "| --- |" + " --- |" * len(links)]
    for name in sorted(set().union(*modules), key=str.casefold):
        values = [m.get(name, "—") for m in modules]
        cells = [val if val == values[0] else f"**{val}**" for val in values]
        rows.append("| " + name + " | " + " | ".join(cells) + " |")
    return rows


def pages(index):
    home = ["| 用途 | 版本 | 游玩纯净包 · Windows x64 | 开发包 · 源码 |",
            "| --- | --- | --- | --- |"]
    play, dev = [], []
    for pair in index["packages"]:
        v, p, d = pair["version"], pair["play"], pair["dev"]
        stable = pair["channel"] == "stable"
        label = "日常游玩 · 稳定" if stable else "私人联测 · 候选"
        folder = paths(v)[0]
        docs = COOP if stable else folder
        mib = round(p["bytes"] / (1 << 20))
        home.append(f"| {label} | **{v}** | [下载游玩 ZIP · {mib} MiB]({p['url']}) · "
                    f"[安装与回退]({docs}/安装指南.md) | [下载源码 ZIP]({d['url']}) · "
                    f"[浏览源码]({URL}/tree/{d['tag']}) |")
        play += [f"## {label} · {v}", "",
                 f"**[下载 {p['name']}]({p['url']})** · {mib} MiB · "
                 f"[安装与回退](../{docs}/安装指南.md) · [AI 安装协议](../{docs}/AI-INSTALL.md) · "
                 f"[验证范围](../{folder}/验证.md)", "",
                 f"{pair['released']} · Steam {pair['gameBuild']} · {pair['maps']} 张地图 · "
                 f"{pair['units']} 个单位 · [固定清单](../{pair['record']})", "",
                 "| 核对时机 | 应当一致的值 |", "| --- | --- |",
                 f"| [下载后核对 ZIP 的 SHA-256](../{folder}/SHA256SUMS.txt) | `{p['sha256']}` |",
                 f"| 首启退出后用 02 核对联机文件码 | `{pair['expectedCode']}` |", ""]
        dev += [f"## {label} · {v}", "",
                f"**[下载开发 ZIP]({d['url']})** · [浏览 {d['tag']}]({URL}/tree/{d['tag']}) · "
                f"[逐文件清单]({URL}/blob/{d['tag']}/DEVKIT.json) · "
                f"[对应游玩版提交 {d['releaseCommit'][:7]}]({URL}/tree/{d['releaseCommit']})", "",
                f"`{d['files']}` 个文件，开发提交 `{d['commit']}`。解压到新目录后核验，或用 Git 只取此版本。", "",
                "~~~powershell",
                f"python -B verify.py --manifest-sha256 {d['manifestSha256']}",
                "~~~", "", "~~~powershell",
                f"git clone --depth 1 --single-branch --branch {d['tag']} {URL}.git DoW4-Dev-{v}",
                "~~~", ""]
    history = ["| 版本 | 发布日期 | 状态 | 游玩包记录 | 开发包 |", "| --- | --- | --- | --- |"]
    for r in sorted(index["packages"] + index["archived"], key=newest, reverse=True):
        channel = r.get("channel", "archived")
        label = {"stable": "默认稳定版", "candidate": "仅供联测", "archived": "已归档，停止分发"}[channel]
        source = f"[{r['dev']['tag']}]({r['dev']['url']})" if "dev" in r else "仅供追溯"
        history.append(f"| {r['version']} | {r['released']} | {label} | [发行清单](../{r['record']}) | {source} |")
    return {"README.md": home, "游玩纯净包/README.md": play, "开发包/README.md": dev,
            "版本管理/README.md": history, "plugins/README.md": module_table(index["packages"])}


def rendered(path, body):
    old = path.read_text(encoding="utf-8")
    check(old.count(START) == old.count(END) == 1 and old.index(START) < old.index(END), str(path))
    return (old.split(START)[0] + START + "\n\n" + "\n".join(body).strip() +
            "\n\n" + END + old.split(END)[1]).encode()


def run(write=False, tags=False):
    old = json.loads(INDEX.read_bytes()) if INDEX.exists() else {}
    index = generate(old, write or tags)
    outputs = {INDEX: encoded(index)}
    for name, body in pages(index).items():
        outputs[ROOT / name] = rendered(ROOT / name, body)
    for path, data in outputs.items():
        if write:
            path.write_bytes(data)
        else:
            check(path.read_bytes() == data, f"Out of date: {path}")
    print("OK", ", ".join(channels().values()), "/", len(index["archived"]), "archived")


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--tags", action="store_true", help="also check source trees and release tags")
    ap.add_argument("--write", action="store_true", help="verify tags and generate the index and tables")
    args = ap.parse_args()
    run(args.write, args.tags)
