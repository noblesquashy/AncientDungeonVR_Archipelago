"""DeathLink test helper for a live server (needs: py -m pip install websockets).

    py tools/deathlink.py send  --server localhost:38281 --slot ADVR [--cause "Tester fell in a pit."]
    py tools/deathlink.py watch --server localhost:38281 --slot ADVR

send:  sends one DeathLink, as another player would (source "DeathLink Tester": the plugin ignores deaths
       whose source is its own slot name). The game dies only inside a run, with DeathLink on in the seed.
watch: prints every DeathLink the server passes on, the game's own included, until stopped (Ctrl+C), and
       appends them to UserData\\ADVRArchipelago\\deathlink_watch.log. Reconnects if the server restarts.
Both connect as a text-only client of the slot, like tools/ap_send.py --server.
"""
from __future__ import annotations

import asyncio
import json
import sys
import time
from datetime import datetime

from advr_common import AP_DIR

LOG = AP_DIR / "deathlink_watch.log"
SOURCE = "DeathLink Tester"


async def connect(server: str, slot: str, tags: list[str]):
    import websockets
    uri = server if "://" in server else f"ws://{server}"
    ws = await websockets.connect(uri, max_size=None)
    await ws.recv()  # RoomInfo
    await ws.send(json.dumps([{
        "cmd": "Connect", "password": "", "game": "", "name": slot, "uuid": f"advr-deathlink-{tags[-1]}",
        "version": {"major": 0, "minor": 6, "build": 7, "class": "Version"},
        "items_handling": 0, "tags": tags, "slot_data": False,
    }]))
    deadline = time.monotonic() + 5
    while time.monotonic() < deadline:
        for pk in json.loads(await asyncio.wait_for(ws.recv(), 5)):
            if pk.get("cmd") == "Connected":
                return ws
            if pk.get("cmd") == "ConnectionRefused":
                sys.exit(f"not connected: {pk}")
    sys.exit("not connected: no answer")


async def send(server: str, slot: str, cause: str) -> None:
    ws = await connect(server, slot, ["TextOnly", "send"])
    await ws.send(json.dumps([{"cmd": "Bounce", "tags": ["DeathLink"],
                               "data": {"time": time.time(), "source": SOURCE, "cause": cause}}]))
    await asyncio.sleep(0.5)
    await ws.close()
    print(f"DeathLink sent: {cause}")


async def watch(server: str, slot: str) -> None:
    print(f"watching DeathLinks on {server} (Ctrl+C to stop); log: {LOG}")
    while True:
        try:
            ws = await connect(server, slot, ["TextOnly", "DeathLink"])
            print("connected")
            async for raw in ws:
                for pk in json.loads(raw):
                    if pk.get("cmd") == "Bounced" and "DeathLink" in pk.get("tags", []):
                        d = pk.get("data", {})
                        line = (f"{datetime.now():%Y-%m-%d %H:%M:%S} DEATHLINK source={d.get('source')!r} "
                                f"cause={d.get('cause')!r} time={d.get('time')}")
                        print(line, flush=True)
                        with open(LOG, "a", encoding="utf-8") as f:
                            f.write(line + "\n")
        except Exception as e:  # server down or restarted: try again (a refused login still exits)
            print(f"connection lost ({type(e).__name__}); retrying in 5 s", flush=True)
            await asyncio.sleep(5)


def main() -> None:
    args = sys.argv[1:]
    if not args or args[0] not in ("send", "watch"):
        sys.exit(__doc__)
    mode, opts, rest = args[0], {}, args[1:]
    while rest:
        if rest[0] not in ("--server", "--slot", "--cause") or len(rest) < 2:
            sys.exit(__doc__)
        opts[rest[0]] = rest[1]
        rest = rest[2:]
    server, slot = opts.get("--server", "localhost:38281"), opts.get("--slot", "ADVR")
    if mode == "send":
        asyncio.run(send(server, slot, opts.get("--cause", f"{SOURCE} died.")))
    else:
        try:
            asyncio.run(watch(server, slot))
        except KeyboardInterrupt:
            pass


if __name__ == "__main__":
    main()
