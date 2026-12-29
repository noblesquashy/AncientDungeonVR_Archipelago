"""Builds the player release: dist/release/ADVR-Archipelago-<version>/ and a .zip of it.

    py tools/build_release.py

Steps: export the apworld options for the YAML maker (tools/export_options.py), build the plugin (without
touching the game folder) and the setup app (which embeds the plugin and the options), then put together:
    ADVR Archipelago Setup.exe        the setup app (install, vanilla/AP switch, YAML maker)
    README.md                         the player guide (release/README.md)
    Manual install/ADVRArchipelago.dll  the plugin alone, for installing by hand
    For the host/ancient_dungeon_vr.apworld, Ancient Dungeon VR.yaml (template)
    Licenses/                         Archipelago logo credit, MelonLoader note
The version is the plugin's (APClientMod.Version); the apworld comes from dist/ (tools/build_apworld.py),
checked against the world version in archipelago.json.
"""
import json
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PLUGIN = ROOT / "plugin" / "APClient"
INSTALLER = ROOT / "installer"
WORLD = ROOT / "apworld" / "ancient_dungeon_vr"
APWORLD = ROOT / "dist" / "ancient_dungeon_vr.apworld"


def run(cmd, cwd):
    print(">", " ".join(str(c) for c in cmd))
    r = subprocess.run(cmd, cwd=cwd, capture_output=True, text=True)
    if r.returncode != 0:
        print(r.stdout[-4000:], r.stderr[-4000:])
        sys.exit(f"failed: {cmd[0]}")


def main() -> None:
    m = re.search(r'Version\s*=\s*"([^"]+)"', (PLUGIN / "APClientMod.cs").read_text(encoding="utf-8"))
    version = m.group(1)
    world = json.loads((WORLD / "archipelago.json").read_text(encoding="utf-8"))["world_version"]

    if not APWORLD.exists():
        sys.exit(f"{APWORLD.relative_to(ROOT)} is missing: run tools/build_apworld.py first")
    with zipfile.ZipFile(APWORLD) as z:
        packed = json.loads(z.read("ancient_dungeon_vr/archipelago.json"))["world_version"]
    if packed != world:
        sys.exit(f"dist apworld is {packed}, archipelago.json says {world}: run tools/build_apworld.py first")

    run([sys.executable, str(ROOT / "tools" / "export_options.py")], ROOT)
    run(["dotnet", "build", "-c", "Release", "-p:Deploy=false", f"-p:Version={version}"], PLUGIN)
    plugin_dll = PLUGIN / "bin" / "Release" / "net6.0" / "ADVRArchipelago.dll"
    run(["dotnet", "build", "-c", "Release", f"-p:Version={version}", f"-p:PluginDll={plugin_dll}"], INSTALLER)
    setup_exe = INSTALLER / "bin" / "Release" / "net48" / "ADVR Archipelago Setup.exe"

    out = ROOT / "dist" / "release" / f"ADVR-Archipelago-{version}"
    if out.exists():
        shutil.rmtree(out)
    (out / "Manual install").mkdir(parents=True)
    (out / "For the host").mkdir()
    (out / "Licenses").mkdir()
    shutil.copy2(setup_exe, out / setup_exe.name)
    shutil.copy2(ROOT / "release" / "README.md", out / "README.md")
    shutil.copy2(plugin_dll, out / "Manual install" / plugin_dll.name)
    shutil.copy2(APWORLD, out / "For the host" / APWORLD.name)
    shutil.copy2(ROOT / "yaml" / "Ancient Dungeon VR.yaml", out / "For the host" / "Ancient Dungeon VR.yaml")
    shutil.copy2(PLUGIN / "Resources" / "AP-LOGO-LICENSE.txt", out / "Licenses" / "Archipelago logo.txt")
    shutil.copy2(ROOT / "release" / "MelonLoader.txt", out / "Licenses" / "MelonLoader.txt")

    zip_path = out.parent / (out.name + ".zip")  # not with_suffix: the version has dots
    zip_path.unlink(missing_ok=True)
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
        for f in sorted(out.rglob("*")):
            if f.is_file():
                z.write(f, Path(out.name) / f.relative_to(out))
    print(f"release {version} (apworld {world}): {out.relative_to(ROOT)}")
    print(f"zip: {zip_path.relative_to(ROOT)} ({zip_path.stat().st_size // 1024} KB)")


if __name__ == "__main__":
    main()
