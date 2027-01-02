"""Builds the player release: dist/release/ADVR-Archipelago-<version>/ and a .zip of it.

    py tools/build_release.py

Steps: export the apworld options for the YAML maker (tools/export_options.py), build the plugin (without
touching the game folder) and the setup app (which embeds the plugin and the options), then put together:
    ADVR Archipelago Setup.exe        the setup app (install, vanilla/AP switch, YAML maker)
    README.md                         the player guide (the repo's README.md)
    Manual install/ADVRArchipelago.dll  the plugin alone, for installing by hand
    For the host/ancient_dungeon_vr.apworld, Ancient Dungeon VR.yaml (template)
    Licenses/                         Archipelago logo credit, MelonLoader note
and dist/release/assets/, the files uploaded to the GitHub release one by one:
    ADVR-Archipelago-Setup-<version>.exe, ADVRArchipelago.dll, ancient_dungeon_vr.apworld,
    Ancient-Dungeon-VR-default.yaml (default settings, name Player{number}, same format as the YAML maker),
    ADVR-Archipelago-<version>.zip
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


def default_yaml(version: str) -> str:
    """The YAML maker's format (installer/YamlMaker.cs ToYaml) with every option at its default."""
    o = json.loads((INSTALLER / "options.json").read_text(encoding="utf-8"))
    game = o["game"]
    lines = [
        f"# {game}: Archipelago player settings (all defaults).",
        f"# From the ADVR Archipelago {version} release. Set name to your player name, change what you like",
        "# (true/false, a number in the range given, or one of the choices), and send this file to the person generating the seed.",
        "name: Player{number}",
        f"description: 'Default settings, ADVR Archipelago {version}'",
        f"game: {game}",
        "requires:",
        f"  version: {o['minimum_ap_version']}",
        "  game:",
        f"    {game}: {o['world_version']}",
        f"{game}:",
        "  progression_balancing: 50",
        "  accessibility: full",
    ]
    for g in o["groups"]:
        lines.append(f"  # {g['title']}")
        for opt in g["options"]:
            if opt["kind"] == "toggle":
                value, note = ("true" if opt["default"] else "false"), opt["display_name"]
            elif opt["kind"] == "choice":
                names = [c["name"] for c in opt["choices"]]
                value = next(c["name"] for c in opt["choices"] if c["value"] == opt["default"])
                note = f"{opt['display_name']} ({', '.join(names)})"
            else:
                value, note = str(opt["default"]), f"{opt['display_name']} ({opt['min']} to {opt['max']})"
            lines.append(f"  {opt['key']}: {value}   # {note}")
    return "\n".join(lines) + "\n"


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
    shutil.copy2(ROOT / "README.md", out / "README.md")
    shutil.copy2(plugin_dll, out / "Manual install" / plugin_dll.name)
    shutil.copy2(APWORLD, out / "For the host" / APWORLD.name)
    (out / "For the host" / "Ancient-Dungeon-VR-default.yaml").write_text(default_yaml(version), encoding="utf-8")
    shutil.copy2(PLUGIN / "Resources" / "AP-LOGO-LICENSE.txt", out / "Licenses" / "Archipelago logo.txt")
    shutil.copy2(ROOT / "release" / "MelonLoader.txt", out / "Licenses" / "MelonLoader.txt")

    zip_path = out.parent / (out.name + ".zip")  # not with_suffix: the version has dots
    zip_path.unlink(missing_ok=True)
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
        for f in sorted(out.rglob("*")):
            if f.is_file():
                z.write(f, Path(out.name) / f.relative_to(out))
    assets = out.parent / "assets"
    if assets.exists():
        shutil.rmtree(assets)
    assets.mkdir()
    shutil.copy2(setup_exe, assets / f"ADVR-Archipelago-Setup-{version}.exe")
    shutil.copy2(plugin_dll, assets / plugin_dll.name)
    shutil.copy2(APWORLD, assets / APWORLD.name)
    (assets / "Ancient-Dungeon-VR-default.yaml").write_text(default_yaml(version), encoding="utf-8")
    shutil.copy2(zip_path, assets / zip_path.name)
    print(f"release {version} (apworld {world}): {out.relative_to(ROOT)}")
    print(f"assets: {', '.join(sorted(f.name for f in assets.iterdir()))}")
    print(f"zip: {zip_path.relative_to(ROOT)} ({zip_path.stat().st_size // 1024} KB)")


if __name__ == "__main__":
    main()
