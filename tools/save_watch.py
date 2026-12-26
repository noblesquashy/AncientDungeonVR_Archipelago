"""Watch ADVR's save files during a play session and log exactly what changes.

    py tools/save_watch.py            # runs until stopped (Ctrl+C) or 8 hours

Every few seconds it checks every Slot_*/AncientSave_*.es3 plus save_metadata.json. When one
changes, it parses it (ES3 files are almost-JSON; see parse_es3) and appends a key-level diff to
<game>\\UserData\\ADVRArchipelago\\scout\\save_diffs_<time>.log. Dictionaries (bestiary,
statistics ...) and lists (specialEventsFound ...) are diffed one level deeper. It also keeps
the first and latest version of each changed save in scout\\snapshots\\ for later study.
Read-only: it never writes to the game's save folder.
"""
import json
import re
import shutil
import sys
import time
from datetime import datetime
from pathlib import Path

SAVES = Path.home() / "AppData" / "LocalLow" / "Erthu" / "Ancient_Dungeon"
OUT = Path(r"E:\SteamLibrary\steamapps\common\Ancient Dungeon VR\UserData\ADVRArchipelago\scout")
POLL = 2.0

TYPE_THEN_VALUE = re.compile(r'("__type"\s*:\s*"(?:[^"\\]|\\.)*")(?=\s*[^\s,}])')


def parse_es3(text: str) -> dict:
    """ES3 writes `"__type" : "int"42` (value glued on, no key) inside dictionaries; add the key."""
    return json.loads(TYPE_THEN_VALUE.sub(r'\1,"value":', text))


def unwrap(v):
    if isinstance(v, dict) and "__type" in v:
        v = v.get("value")
    if isinstance(v, dict):
        return {k: unwrap(x) for k, x in v.items()}
    if isinstance(v, list):
        return [unwrap(x) for x in v]
    return v


def load(path: Path):
    text = path.read_text(encoding="utf-8-sig", errors="replace")
    data = parse_es3(text) if path.suffix == ".es3" else json.loads(text)
    return {k: unwrap(v) for k, v in data.items()}


def short(v, n=160):
    s = json.dumps(v, ensure_ascii=False)
    return s if len(s) <= n else s[:n] + "..."


def diff(old: dict, new: dict):
    lines = []
    for k in sorted(set(old) | set(new)):
        a, b = old.get(k, "<missing>"), new.get(k, "<missing>")
        if a == b:
            continue
        if isinstance(a, dict) and isinstance(b, dict):
            for sk in sorted(set(a) | set(b)):
                if a.get(sk, "<missing>") != b.get(sk, "<missing>"):
                    lines.append(f"  {k}.{sk}: {short(a.get(sk, '<missing>'))} -> {short(b.get(sk, '<missing>'))}")
        elif isinstance(a, list) and isinstance(b, list):
            sa = {json.dumps(x, sort_keys=True) for x in a}
            sb = {json.dumps(x, sort_keys=True) for x in b}
            for x in sorted(sb - sa):
                lines.append(f"  {k} + {x[:200]}")
            for x in sorted(sa - sb):
                lines.append(f"  {k} - {x[:200]}")
            if not (sb - sa or sa - sb):
                lines.append(f"  {k}: reordered/duplicates ({len(a)} -> {len(b)} entries)")
        else:
            lines.append(f"  {k}: {short(a)} -> {short(b)}")
    return lines


def watched():
    files = list(SAVES.glob("Slot_*/AncientSave_*.es3"))
    meta = SAVES / "save_metadata.json"
    if meta.exists():
        files.append(meta)
    return files


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "snapshots").mkdir(exist_ok=True)
    log = OUT / f"save_diffs_{datetime.now():%Y%m%d_%H%M%S}.log"
    seen = {}  # path -> (mtime, data)
    for p in watched():
        try:
            seen[p] = (p.stat().st_mtime, load(p))
        except Exception as e:
            seen[p] = (p.stat().st_mtime, {})
            print("unreadable at start:", p, e)
    with log.open("a", encoding="utf-8") as f:
        f.write(f"# save watch started {datetime.now():%Y-%m-%d %H:%M:%S}; {len(seen)} files\n")
    print(f"watching {len(seen)} save files; diffs -> {log}", flush=True)

    deadline = time.time() + 8 * 3600
    while time.time() < deadline:
        for p in watched():
            try:
                m = p.stat().st_mtime
            except FileNotFoundError:
                continue
            if p in seen and seen[p][0] == m:
                continue
            time.sleep(0.5)  # let the game finish writing
            try:
                data = load(p)
            except Exception as e:
                print("parse failed (will retry):", p.name, e, flush=True)
                continue
            old = seen.get(p, (0, {}))[1]
            lines = diff(old, data) if p in seen else [f"  new file with {len(data)} keys"]
            seen[p] = (p.stat().st_mtime, data)
            rel = p.relative_to(SAVES)
            snap = OUT / "snapshots" / str(rel).replace("\\", "_").replace("/", "_")
            first = snap.with_name(snap.stem + ".first" + snap.suffix)
            if not first.exists() and p.suffix == ".es3":
                shutil.copy2(p, first)
            shutil.copy2(p, snap.with_name(snap.stem + ".latest" + snap.suffix))
            stamp = datetime.now().strftime("%H:%M:%S")
            with log.open("a", encoding="utf-8") as f:
                f.write(f"\n[{stamp}] {rel}: {len(lines)} changes\n")
                f.write("\n".join(lines) + "\n")
            print(f"[{stamp}] {rel}: {len(lines)} changes", flush=True)
        time.sleep(POLL)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        sys.exit(0)
