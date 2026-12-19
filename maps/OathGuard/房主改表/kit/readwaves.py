"""Read the editable cells of the cooperative defence workbook. Python 3.9+.

No Office or third-party packages. The roster is rebuilt from literal inputs and
the original reference only. Formula results and workbook metadata never supply
game identifiers, model counts, or script instructions.
"""
from decimal import Decimal, InvalidOperation
from pathlib import Path
import json
import posixpath
import re
import xml.etree.ElementTree as ET
import zipfile

_OVERVIEW = "波次总览"
_GROUPS = "进攻编组"
_LANES = ("左路", "中路", "右路")
_FIRST = 8
_LAST = 207
_MAX_XML = 8 * 1024 * 1024


def _check(ok, message):
    if not ok:
        raise ValueError(message)


def _tag(s):
    return s.rsplit("}", 1)[-1]


def _xml(archive, part):
    try:
        size = archive.getinfo(part).file_size
    except KeyError:
        raise ValueError(f"工作簿缺少 {part}，请使用配套的 .xlsx 文件。") from None
    _check(size <= _MAX_XML, f"工作簿中的 {part} 过大，请使用原始模板。")
    data = archive.read(part)
    if b"<!DOCTYPE" in data.upper().replace(b"\0", b""):
        raise ValueError(f"工作簿 {part} 含不支持的 XML 声明。")
    node = ET.fromstring(data)
    for elem in node.iter():
        elem.tag = _tag(elem.tag)
    return node


def _part(rel):
    target = rel.get("Target", "")
    _check(rel.get("TargetMode", "Internal") == "Internal" and target and
           "\\" not in target and ":" not in target,
           "只接受工作簿内的工作表和字符串表。")
    name = posixpath.normpath(posixpath.join("xl", target)).lstrip("/")
    _check(name.startswith("xl/"), "工作表引用路径异常。")
    return name


def _text(node):
    # Ignore phonetic annotations, but retain all runs of rich Chinese text.
    if node is None:
        return ""
    parts = []
    for child in node:
        if child.tag == "t":
            parts.append(child.text or "")
        elif child.tag == "r":
            parts.append(child.findtext("t") or "")
    return "".join(parts).strip()


def _value(cell, pool, label):
    # Reject even shared or array formulas with benign-looking cached results.
    _check(cell.find("f") is None, f"{label} 不能含公式，请粘贴数值或文本。")
    typ = cell.get("t", "n")
    raw = (cell.findtext("v") or "").strip()
    if typ == "inlineStr":
        text = _text(cell.find("is"))
    elif not raw:
        return None
    elif typ == "s":
        _check(bool(re.fullmatch(r"[0-9]{1,7}", raw)) and int(raw) < len(pool),
               f"{label} 引用了不存在的字符串。")
        text = pool[int(raw)]
    elif typ == "n":
        _check(len(raw) <= 48 and bool(re.fullmatch(
            r"[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]{1,4})?", raw)),
            f"{label} 数值格式有误。")
        try:
            return Decimal(raw)
        except InvalidOperation:
            raise ValueError(f"{label} 数值格式有误。") from None
    elif typ == "str":
        text = raw
    else:
        raise ValueError(f"{label} 请使用普通文本或数字，不能用布尔值、错误值或日期。")
    _check(not text.startswith(("=", "+", "-", "@")), f"{label} 不允许公式或命令。")
    return text or None


def _cells(sheet, root, pool):
    cols = "BC" if sheet == _OVERVIEW else "BCDEF"
    vals = {}
    for row in root.findall("sheetData/row"):
        for cell in row.findall("c"):
            address = cell.get("r", "").upper()
            m = re.fullmatch(r"([A-Z]{1,3})([1-9][0-9]{0,6})", address)
            _check(m is not None, f"「{sheet}」中存在无效的单元格地址。")
            col, row_text = m.groups()
            n = int(row_text)
            if col not in cols or n < _FIRST or (sheet == _OVERVIEW and n > 27):
                continue
            where = f"「{sheet}」{address}"
            _check(row.get("r", row_text) == row_text, f"{where} 行号有误。")
            _check(address not in vals, f"{where} 单元格重复。")
            v = _value(cell, pool, where)
            if n > _LAST:
                _check(v is None, f"{where} 位于导入范围外，请移至第 8 至 207 行的空白位置。")
            else:
                vals[address] = v
    return vals


def _inputs(archive):
    names = archive.namelist()
    _check(len(names) == len(set(names)), "工作簿包含重复文件。")
    doc = _xml(archive, "xl/workbook.xml")
    rels = _xml(archive, "xl/_rels/workbook.xml.rels")
    by_id = {rel.get("Id"): rel for rel in rels}
    _check(len(by_id) == len(rels), "工作簿含重复的工作表引用。")
    shared = [rel for rel in rels if rel.get("Type", "").endswith("/sharedStrings")]
    _check(len(shared) <= 1, "工作簿包含多份字符串表。")
    pool = ([_text(s) for s in _xml(archive, _part(shared[0])).findall("si")]
            if shared else [])
    data = {}
    for name in (_OVERVIEW, _GROUPS):
        found = [s for s in doc.findall("sheets/sheet") if s.get("name") == name]
        _check(len(found) == 1, f"缺少或重复工作表「{name}」，请恢复原始表名。")
        rid = next((v for k, v in found[0].attrib.items() if _tag(k) == "id"), None)
        rel = by_id.get(rid)
        _check(rel is not None and rel.get("Type", "").endswith("/worksheet"),
               f"找不到工作表「{name}」的内容。")
        data[name] = _cells(name, _xml(archive, _part(rel)), pool)
    return data[_OVERVIEW], data[_GROUPS]


def _reference(path):
    rows = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    _check(isinstance(rows, list) and rows, "兵种参考文件格式错误。")
    result = {}
    for r in rows:
        _check(isinstance(r, dict), "兵种参考表中有无效记录。")
        name, code, size = (r.get(k) for k in ("name", "unit", "size"))
        _check(isinstance(name, str) and name and isinstance(code, str) and
               (code=="unit_spm_primarch_lion" or bool(re.fullmatch(r"unit_(?:nec|adm|spm|ork)_[a-z0-9_]+_default", code))) and
               type(size) is int and 1 <= size <= 180,
               "兵种参考表中有无效名称、代码或编制。")
        _check(result.setdefault(name, (code, size)) == (code, size),
               f"兵种参考表的「{name}」记录不一致。")
    return result


def _integer(v, lo, hi, where):
    _check(isinstance(v, Decimal) and v.is_finite() and
           lo <= v <= hi and v == v.to_integral_value(),
           f"{where} 必须填写 {lo} 至 {hi} 的整数，请使用数字格式。")
    return int(v)


def _parse(over, detail, units):
    prep = {}
    waves = {n: [] for n in range(1, 21)}
    result = []
    for n in waves:
        i = n + 7
        _check(over.get(f"B{i}") == n, f"「波次总览」B{i} 应为第 {n} 波，请恢复波次顺序。")
        prep[n] = _integer(over.get(f"C{i}"), 0, 300, f"「波次总览」C{i} 准备秒数")
    for i in range(_FIRST, _LAST + 1):
        values = [detail.get(f"{col}{i}") for col in "BCDEF"]
        if all(v is None for v in values):
            continue
        number, lane, delay, name, count = values
        n = _integer(number, 1, 20, f"「进攻编组」B{i} 波次")
        count = _integer(count, 0, 12, f"「进攻编组」F{i} 队数")
        if count == 0:
            continue
        _check(lane in _LANES, f"「进攻编组」C{i} 路线须选择左路、中路或右路。")
        delay = _integer(delay, 0, 60, f"「进攻编组」D{i} 延时秒数")
        _check(name in units, f"「进攻编组」E{i} 请从下拉列表中选择兵种。")
        code, size = units[name]
        record = dict(wave=n, prep=prep[n], lane=lane, delay=delay,
                      unit=code, name=name, count=count, size=size)
        result.append(record)
        waves[n].append((i, record))
    for n, batch in waves.items():
        _check(batch, f"「进攻编组」B8:F207 第 {n} 波没有有效编组，至少保留一队。")
        squads = models = 0
        for i, r in batch:
            squads += r["count"]
            models += r["count"] * r["size"]
            _check(squads <= 40, f"「进攻编组」F{i} 第 {n} 波累计超过 40 队。")
            _check(models <= 180, f"「进攻编组」E{i}:F{i} 第 {n} 波累计超过 180 个模型。")
        _check(any(r["delay"] == 0 for _, r in batch),
               f"「进攻编组」D{batch[0][0]} 等，第 {n} 波至少要有一组有效编组延时为 0 秒。")
    return result


def readwaves(book: Path, reference: Path) -> list:
    """Read a saved .xlsx without evaluating formulas or changing either file.

    The caller supplies the shipped JSON as reference, then passes the return
    value to defense.validate before generating any map files.
    """
    try:
        with zipfile.ZipFile(Path(book), "r") as archive:
            over, detail = _inputs(archive)
    except (zipfile.BadZipFile, ET.ParseError, RuntimeError, NotImplementedError) as exc:
        raise ValueError("无法读取工作簿，请保存为未加密的 .xlsx 文件。") from exc
    return _parse(over, detail, _reference(reference))
