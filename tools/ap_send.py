"""Stand-in for the Archipelago server during offline tests of plugin/APClient.

    py tools/ap_send.py "Infested Dungeon Floor"     # send an item (appends to the inbox)
    py tools/ap_send.py "Relic: gold_chime" "Coins x10"
    py tools/ap_send.py --list                       # every valid item name
    py tools/ap_send.py --status                     # items sent + checks the game reported
    py tools/ap_send.py --reset                      # wipe inbox, checks and plugin state
"""
import json
import sys
from pathlib import Path

from advr_common import AP_DIR, FLOOR_UNLOCKS, ONE_SHOTS, RELIC_PREFIX

INBOX, CHECKS, STATE = AP_DIR / "inbox.jsonl", AP_DIR / "checks.jsonl", AP_DIR / "state.json"


def known(name: str) -> bool:
    return name in FLOOR_UNLOCKS.values() or name in ONE_SHOTS or name.startswith(RELIC_PREFIX)


def lines(path: Path) -> list[dict]:
    if not path.exists():
        return []
    return [json.loads(l) for l in path.read_text(encoding="utf-8").splitlines() if l.strip()]


def status() -> None:
    items = lines(INBOX)
    print(f"items sent ({len(items)}):")
    for i, it in enumerate(items, 1):
        print(f"  {i:3}. {it['name']}")
    checks = lines(CHECKS)
    print(f"checks reported by the game ({len(checks)}):")
    for c in checks:
        print(f"  {c['time']}  {c['id']}  {c['name']}")
    if STATE.exists():
        s = json.loads(STATE.read_text(encoding="utf-8"))
        print(f"relic counts per floor: {s.get('RelicCounts')}, one-shots applied: {s.get('OneShotApplied')}, goal: {s.get('GoalDone')}")


def send(names: list[str]) -> None:
    with INBOX.open("a", encoding="utf-8") as f:
        for name in names:
            if not known(name):
                print(f"warning: '{name}' is not a known item (see --list); sending anyway")
            f.write(json.dumps({"name": name}) + "\n")
            print("sent:", name)


def main() -> None:
    args = sys.argv[1:]
    if not args:
        sys.exit(__doc__)
    AP_DIR.mkdir(parents=True, exist_ok=True)
    if args == ["--list"]:
        print("\n".join([*FLOOR_UNLOCKS.values(), *ONE_SHOTS, RELIC_PREFIX + "<relic_id>"]))
    elif args == ["--status"]:
        status()
    elif args == ["--reset"]:
        for p in (INBOX, CHECKS, STATE):
            p.unlink(missing_ok=True)
        INBOX.write_text("", encoding="utf-8")
        print("reset: inbox, checks and state cleared (restart the game so the plugin reloads)")
    else:
        send(args)


if __name__ == "__main__":
    main()
