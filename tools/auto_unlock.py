"""Offline test helper: plays the AP server's part for floor unlocks during a test session
(offline test mode: server "offline" in the game's Archipelago menu).

    py tools/auto_unlock.py                    # hold back nothing
    py tools/auto_unlock.py WHISPERING_ROOMS   # never unlock these floors (DUNGEON_FLOOR names)

Waits for the next game session, then tails MelonLoader's Latest.log. When the plugin refuses
the player at a floor or connector (sealed hole, refused gate, sealed side opening), it sends
that floor's unlock item with ap_send.py DELAY seconds later, once per floor. Holding a floor
back tests a two-way descent with one way open and one shut. Stops when the game closes, or
after 6 hours.
"""
import re
import subprocess
import sys
import time
from pathlib import Path

from advr_common import FLOOR_UNLOCKS, MELON_LOG

SEND = [sys.executable, str(Path(__file__).with_name("ap_send.py"))]
LOADED = "[AP] ADVR Archipelago "        # the plugin's first log line, APClientMod.OnInitializeMelon
CLOSED = "Preferences Saved!"            # MelonLoader's last line when the game quits
DELAY = 10
REFUSALS = [re.compile(p) for p in (r"SEALED way down to (\w+)", r"gate refused player: (\w+)", r"SEALED side opening to (\w+)")]


def say(msg: str) -> None:
    print(time.strftime("%H:%M:%S"), msg, flush=True)


def first_line() -> str:
    try:
        with MELON_LOG.open("r", encoding="utf-8", errors="replace") as f:
            return f.readline()
    except FileNotFoundError:
        return ""


def main() -> None:
    hold = set(sys.argv[1:])
    if unknown := hold - FLOOR_UNLOCKS.keys():
        sys.exit(f"unknown floor(s): {', '.join(unknown)}; use one of {', '.join(FLOOR_UNLOCKS)}")
    say(f"waiting for the next game session (holding back: {', '.join(hold) or 'nothing'}) ...")
    old_first = first_line()
    pos = MELON_LOG.stat().st_size if MELON_LOG.exists() else 0
    started, sent, pending = False, set(), []
    deadline = time.time() + 6 * 3600
    while time.time() < deadline:
        head = first_line()
        if head != old_first or (MELON_LOG.exists() and MELON_LOG.stat().st_size < pos):
            old_first, pos = head, 0  # a new session rewrote the log
        try:
            with MELON_LOG.open("r", encoding="utf-8", errors="replace") as f:
                f.seek(pos)
                chunk = f.read()
                pos = f.tell()
        except FileNotFoundError:
            chunk = ""
        for line in chunk.splitlines():
            if not started:
                if LOADED in line:
                    started = True
                    say("game started, watching")
                continue
            if "[AP]" in line and "probe #" not in line:
                say("log: " + line.split("[AP]", 1)[1].strip()[:220])
            for pat in REFUSALS:
                m = pat.search(line)
                floor = m.group(1) if m else None
                if floor in FLOOR_UNLOCKS and floor not in sent and floor not in hold:
                    sent.add(floor)
                    pending.append((time.time() + DELAY, FLOOR_UNLOCKS[floor]))
                    say(f"refused at {floor} -> sending '{FLOOR_UNLOCKS[floor]}' in {DELAY} s")
        for due in [p for p in pending if p[0] <= time.time()]:
            pending.remove(due)
            subprocess.run(SEND + [due[1]], check=False)
        if started and CLOSED in chunk and not pending:
            say("game closed")
            return
        time.sleep(1)
    say("timed out")


if __name__ == "__main__":
    main()
