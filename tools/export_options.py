"""Writes installer/options.json from the apworld's options.py, for the setup app's YAML maker.

    py tools/export_options.py

Reads options.py without importing Archipelago (ast): each option class's docstring, display_name, default,
range, and whether it is a Toggle or a Range; the option groups (the YAML maker's sections, in order) and the
presets. Versions come from the apworld's archipelago.json. Run by tools/build_release.py; run it by hand
after changing options.py.
"""
import ast
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
WORLD = ROOT / "apworld" / "ancient_dungeon_vr"
OUT = ROOT / "installer" / "options.json"

# Options defined by Archipelago itself (not in options.py).
BUILTIN = {
    "DeathLink": {
        "display_name": "Death Link",
        "kind": "toggle",
        "default": 0,
        "description": "When you die, everyone who enabled Death Link dies. Of course, the reverse is true too.",
    },
}


def clean_doc(doc: str) -> str:
    """Docstring paragraphs joined into plain sentences (line breaks inside a paragraph become spaces)."""
    paras = [" ".join(line.strip() for line in p.splitlines() if line.strip()) for p in doc.strip().split("\n\n")]
    return "\n\n".join(p for p in paras if p)


def literal(node):
    try:
        return ast.literal_eval(node)
    except Exception:
        return None


def main() -> None:
    tree = ast.parse((WORLD / "options.py").read_text(encoding="utf-8"))
    classes = {}
    fields = {}   # class name -> option key (from the dataclass)
    groups = []
    presets = {}
    for node in tree.body:
        if isinstance(node, ast.ClassDef):
            bases = [b.id for b in node.bases if isinstance(b, ast.Name)]
            if "PerGameCommonOptions" in bases:
                for item in node.body:
                    if isinstance(item, ast.AnnAssign) and isinstance(item.annotation, ast.Name):
                        fields[item.annotation.id] = item.target.id
                continue
            kind = ("toggle" if "Toggle" in bases else "range" if {"Range", "SafeRange"} & set(bases)
                    else "choice" if {"Choice", "SafeChoice"} & set(bases) else None)
            if kind is None:
                continue
            info = {"kind": kind, "description": clean_doc(ast.get_docstring(node) or "")}
            for item in node.body:
                if isinstance(item, ast.Assign) and len(item.targets) == 1 and isinstance(item.targets[0], ast.Name):
                    info[item.targets[0].id] = literal(item.value)
            classes[node.name] = info
        elif isinstance(node, ast.Assign) and isinstance(node.targets[0], ast.Name):
            name = node.targets[0].id
            if name == "option_groups":
                for call in node.value.elts:
                    title = literal(call.args[0])
                    members = [e.id for e in call.args[1].elts]
                    groups.append((title, members))
            elif name == "option_presets":
                presets = literal(node.value)

    def option(cls_name: str) -> dict:
        key = fields.get(cls_name)
        if key is None:
            sys.exit(f"{cls_name} is in option_groups but not in the options dataclass")
        src = classes.get(cls_name) or BUILTIN.get(cls_name)
        if src is None:
            sys.exit(f"don't know option class {cls_name}")
        out = {
            "key": key,
            "display_name": src.get("display_name", key),
            "kind": src["kind"],
            "default": int(src.get("default", 0)),
            "description": src["description"],
        }
        if src["kind"] == "range":
            out["min"], out["max"] = int(src["range_start"]), int(src["range_end"])
        if src["kind"] == "choice":
            # option_<name> = value, in class order (the YAML maker's dropdown; the YAML gets the name)
            out["choices"] = [{"name": k[len("option_"):], "value": int(v)} for k, v in src.items()
                              if k.startswith("option_")]
        return out

    grouped = [{"title": t, "options": [option(c) for c in members]} for t, members in groups]
    listed = {o["key"] for g in grouped for o in g["options"]}
    missing = sorted(set(fields.values()) - listed)
    if missing:
        sys.exit(f"options not in any option group (the YAML maker would leave them out): {missing}")

    meta = json.loads((WORLD / "archipelago.json").read_text(encoding="utf-8"))
    data = {
        "game": meta["game"],
        "world_version": meta["world_version"],
        "minimum_ap_version": meta["minimum_ap_version"],
        "groups": grouped,
        "presets": {name: {k: int(v) for k, v in values.items()} for name, values in presets.items()},
    }
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"wrote {OUT.relative_to(ROOT)}: {len(listed)} options in {len(grouped)} groups, {len(presets)} presets")


if __name__ == "__main__":
    main()
