"""核对 PlantUML 用例、实体依据和历史验收编号。"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
UC = ROOT / "docs/03-models/uc"


def check(condition, message):
    if not condition:
        raise SystemExit(message)


def read(path):
    return path.read_text(encoding="utf-8-sig")


def main():
    classes = set()
    for path in (ROOT / "src/Dayline.Domain/Entities").glob("*.cs"):
        classes.update(re.findall(r"public (?:sealed )?class (\w+)", read(path)))
    model = {}
    for path in sorted(UC.glob("UC-*.puml")):
        source = read(path)
        names = re.findall(r'^\s*usecase "(UC\d+) [^"]+" as (UC\d+)', source, re.M)
        check(len(names) == len(re.findall(r"^\s*usecase ", source, re.M)), path)
        annotations = re.findall(r"@entities (UC\d+) (.+)", source)
        check(sorted(a for a, _ in annotations) == sorted(a for a, _ in names), path)
        for label, alias in names:
            check(label == alias and alias not in model, f"{path}: {label} / {alias}")
            entities = set(dict(annotations)[alias].split())
            check(len(entities) >= 2, f"{label}: 少于两个不同实体")
            check(entities <= classes, f"{label}: 未定义实体 {entities - classes}")
            model[alias] = entities
        refs = set(re.findall(r"\bUC\d+\b", source))
        check(refs == {a for a, _ in names}, f"{path}: 存在旧编号或未定义引用")
    matrix = re.findall(r"^\| (UC\d+) \| ([\w, ]+) \| (\d+) \|", read(UC / "实体核对.md"), re.M)
    check(sorted(a for a, _, _ in matrix) == sorted(model), "核对表与图不一致")
    for name, values, size in matrix:
        check(set(values.split(", ")) == model[name] and int(size) == len(model[name]), name)
    trace = read(ROOT / "docs/02-requirements/验收追溯.md")
    rows = re.findall(r"^\| (UC\d+) \| (.+)$", trace, re.M)
    check(sorted(a for a, _ in rows) == sorted(model), "追溯表与图不一致")
    cases = []
    for name, row in rows:
        tests = re.findall(r"AT-(UC\d+)", row)
        check(name in tests, f"{name}: 缺少原验收项")
        cases.extend(tests)
    check(sorted(cases) == [f"UC{i:02}" for i in range(1, 47)], "原验收场景缺失或重复")
    print(f"{len(model)} 个用例，最少 {min(map(len, model.values()))} 个实体，{len(cases)} 个验收场景")


if __name__ == "__main__":
    main()
