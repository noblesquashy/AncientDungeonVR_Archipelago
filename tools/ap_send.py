"""Sends items to the game during a test: offline (server "offline" in the game's Archipelago menu) or live.

    py tools/ap_send.py "Infested Dungeon Floor"      # send an item (appends to the offline inbox)
    py tools/ap_send.py "Potato" "10 Coins" "Heart Container"
    py tools/ap_send.py --list                        # every valid item name
    py tools/ap_send.py --status                      # items sent + checks the game reported
    py tools/ap_send.py --reset                       # start over: moves the offline state aside (kept)

The plugin binds a fresh save to "offline" in this mode; items arrive while it runs. Names are the
apworld's (apworld/ancient_dungeon_vr/data/items.json).

Live test, through a server started with --server_password (needs: py -m pip install websockets):
    py tools/ap_send.py --server localhost:38281 --slot ADVR --admin PASSWORD "Heart Container" "Potato"
It connects as a text-only client of that slot, logs in as admin and runs the server's /send for each
item, as if it came from the server. An argument starting with "/" is a server console command instead:
    py tools/ap_send.py --server localhost:38281 --slot ADVR --admin PASSWORD /save /exit   # stop the server cleanly
(/exit after /save keeps the server's record; restart it with the seed's .zip, never the .apsave: it finds the
.apsave itself. From Git Bash set MSYS_NO_PATHCONV=1, or "/save" arrives as a Windows path.)
"""
import json
import sys
import time
from pathlib import Path

from advr_common import OFFLINE_DIR, load_items

INBOX, STATE, JOURNAL = OFFLINE_DIR / "inbox.jsonl", OFFLINE_DIR / "state.json", OFFLINE_DIR / "journal.txt"


def lines(path: Path) -> list[dict]:
    if not path.exists():
        return []
    return [json.loads(l) for l in path.read_text(encoding="utf-8").splitlines() if l.strip()]


def status() -> None:
    items = lines(INBOX)
    print(f"items sent ({len(items)}):")
    for i, it in enumerate(items, 1):
        print(f"  {i:3}. {it['name']}")
    if JOURNAL.exists():
        checks = [l for l in JOURNAL.read_text(encoding="utf-8").splitlines() if " CHECK " in l or l.endswith(" GOAL")]
        print(f"checks reported by the game ({len(checks)}):")
        for c in checks:
            print("  " + c)
    if STATE.exists():
        s = json.loads(STATE.read_text(encoding="utf-8"))
        print(f"one-shots applied: {s.get('OneShotsApplied')}, goal: {s.get('GoalSent')}, hearts this run: {s.get('RunHearts')}")


def send(names: list[str], known: set[str]) -> None:
    OFFLINE_DIR.mkdir(parents=True, exist_ok=True)
    with INBOX.open("a", encoding="utf-8") as f:
        for name in names:
            if name not in known:
                sys.exit(f"'{name}' is not an item name (see --list); nothing more sent")
            f.write(json.dumps({"name": name}) + "\n")
            print("sent:", name)


def reset() -> None:
    """Moves the offline state folder aside instead of deleting it (nothing is ever deleted)."""
    if not OFFLINE_DIR.exists():
        print("nothing to reset")
        return
    dest = OFFLINE_DIR.with_name(f"offline_old_{time.strftime('%Y%m%d_%H%M%S')}")
    OFFLINE_DIR.rename(dest)
    print(f"offline state moved to {dest}.")
    print("A save bound to 'offline' stays bound: use a new empty save slot for the next offline test.")


async def send_live(server: str, slot: str, admin: str, names: list[str]) -> None:
    import asyncio
    import websockets

    async def replies(ws, seconds: float) -> list[dict]:
        out = []
        try:
            while True:
                out += json.loads(await asyncio.wait_for(ws.recv(), seconds))
        except asyncio.TimeoutError:
            return out

    def show(packets: list[dict]) -> None:
        for pk in packets:
            if pk.get("cmd") == "PrintJSON" and pk.get("type") in (None, "CommandResult", "AdminCommandResult", "Chat"):
                print("  server:", "".join(part.get("text", "") for part in pk.get("data", [])))

    uri = server if "://" in server else f"ws://{server}"
    async with websockets.connect(uri, max_size=None) as ws:
        await ws.recv()  # RoomInfo
        await ws.send(json.dumps([{
            "cmd": "Connect", "password": "", "game": "", "name": slot, "uuid": "advr-ap-send",
            "version": {"major": 0, "minor": 6, "build": 7, "class": "Version"},
            "items_handling": 0, "tags": ["TextOnly", "AP"], "slot_data": False,
        }]))
        answer = await replies(ws, 3)
        if not any(pk.get("cmd") == "Connected" for pk in answer):
            sys.exit(f"not connected: {[pk for pk in answer if pk.get('cmd') == 'ConnectionRefused']}")
        await ws.send(json.dumps([{"cmd": "Say", "text": f"!admin login {admin}"}]))
        show(await replies(ws, 1.5))
        for name in names:
            command = name if name.startswith("/") else f"/send {slot} {name}"
            try:
                await ws.send(json.dumps([{"cmd": "Say", "text": f"!admin {command}"}]))
                print("command:" if name.startswith("/") else "sent:", name)
                show(await replies(ws, 1.0))
            except websockets.ConnectionClosed:
                print("  (the server closed the connection)")
                return


def main() -> None:
    args = sys.argv[1:]
    if not args:
        sys.exit(__doc__)
    items = load_items()
    if args[0] == "--server":
        opts = {}
        while args and args[0] in ("--server", "--slot", "--admin"):
            if len(args) < 2:
                sys.exit(f"{args[0]} needs a value")
            opts[args[0]] = args[1]
            args = args[2:]
        if not {"--slot", "--admin"} <= opts.keys() or not args:
            sys.exit("live mode: --server HOST:PORT --slot NAME --admin PASSWORD ITEM|/COMMAND [...]")
        known = {e["name"] for e in items}
        bad = [n for n in args if n not in known and not n.startswith("/")]
        if bad:
            sys.exit(f"not item names (see --list): {bad}; nothing sent")
        import asyncio
        asyncio.run(send_live(opts["--server"], opts["--slot"], opts["--admin"], args))
        return
    if args == ["--list"]:
        for e in items:
            print(f"{e['category']:12} {e['name']}")
    elif args == ["--status"]:
        status()
    elif args == ["--reset"]:
        reset()
    else:
        send(args, {e["name"] for e in items})


if __name__ == "__main__":
    main()
