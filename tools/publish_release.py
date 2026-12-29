"""Publishes dist/release/assets/ as a GitHub release (run tools/build_release.py first).

    py tools/publish_release.py NOTES.md            # release v<plugin version> with these release notes

Creates the tag v<version> on main and the release "ADVR Archipelago <version>", then uploads every file in
dist/release/assets/. Uses the GitHub login git already has (Windows credential manager, via
`git credential fill`); the token is never printed or stored. The README links to releases/latest, so a
release is never marked pre-release.
"""
import json
import re
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
REPO = "noblesquashy/AncientDungeonVR_Archipelago"
ASSETS = ROOT / "dist" / "release" / "assets"


def main() -> None:
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    notes = Path(sys.argv[1]).read_text(encoding="utf-8")
    version = re.search(r'Version\s*=\s*"([^"]+)"', (ROOT / "plugin" / "APClient" / "APClientMod.cs").read_text(encoding="utf-8")).group(1)
    files = sorted(ASSETS.iterdir()) if ASSETS.exists() else []
    if not any(version in f.name for f in files):
        sys.exit(f"dist/release/assets/ has no {version} files: run tools/build_release.py first")

    cred = subprocess.run(["git", "credential", "fill"], input="protocol=https\nhost=github.com\n\n",
                          capture_output=True, text=True, check=True).stdout
    token = next(l.split("=", 1)[1] for l in cred.splitlines() if l.startswith("password="))

    def call(method, url, data=None, ctype="application/json"):
        body = json.dumps(data).encode() if isinstance(data, dict) else data
        req = urllib.request.Request(url, data=body, method=method, headers={
            "Authorization": f"token {token}", "Accept": "application/vnd.github+json",
            "Content-Type": ctype, "User-Agent": "advr-archipelago-release"})
        try:
            with urllib.request.urlopen(req) as r:
                return json.loads(r.read() or b"{}")
        except urllib.error.HTTPError as e:
            sys.exit(f"{method} {url.split('?')[0]}: {e.code} {e.read().decode()[:300]}")

    rel = call("POST", f"https://api.github.com/repos/{REPO}/releases", {
        "tag_name": f"v{version}", "target_commitish": "main", "name": f"ADVR Archipelago {version}",
        "body": notes, "draft": False, "prerelease": False})
    print("release:", rel["html_url"])
    for f in files:
        ctype = "application/zip" if f.suffix == ".zip" else "application/octet-stream"
        a = call("POST", f"https://uploads.github.com/repos/{REPO}/releases/{rel['id']}/assets?name={urllib.parse.quote(f.name)}",
                 f.read_bytes(), ctype)
        print("uploaded:", a.get("name"), a.get("size"))


if __name__ == "__main__":
    main()
