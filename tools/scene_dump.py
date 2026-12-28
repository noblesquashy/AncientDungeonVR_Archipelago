"""Prints part of the game's scene (level0): objects, RectTransforms and component data (texts, button
click calls, image colours), to design UI that matches the game's menus. Research only; nothing is written.

One-time setup (notes/advr-modding.md, "Reading the game's scene and code"):
  py -m venv <scratch>/upy && <scratch>/upy/Scripts/python.exe -m pip install UnityPy TypeTreeGeneratorAPI
  Cpp2IL.exe (MelonLoader/Dependencies/Il2CppAssemblyGenerator/Cpp2IL) --game-path "<game>"
      --use-processor attributeanalyzer,attributeinjector --output-as dummydll --output-to <scratch>/dummydll2
  (without the two processors the stubs lack [SerializeField] data and component fields don't read)

Usage:
  <scratch>/upy/Scripts/python.exe -I tools/scene_dump.py --stubs <scratch>/dummydll2 SaveSlotWindow@3 bgKeyboard@2
  NAME@DEPTH dumps every object called NAME, DEPTH levels down (default 3); --parents also prints its parent chain.
"""
import argparse
import sys

import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator

sys.stdout.reconfigure(encoding="utf-8")
DEFAULT_GAME = r"E:\SteamLibrary\steamapps\common\Ancient Dungeon VR"


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("roots", nargs="+", help="NAME or NAME@DEPTH")
    ap.add_argument("--game", default=DEFAULT_GAME)
    ap.add_argument("--stubs", required=True, help="Cpp2IL dummydll folder (made with the attribute processors)")
    ap.add_argument("--parents", action="store_true")
    args = ap.parse_args()

    data = args.game + "/Ancient_Dungeon_Data"
    env = UnityPy.load(*(data + "/" + f for f in ("level0", "globalgamemanagers", "globalgamemanagers.assets",
                                                  "sharedassets0.assets", "resources.assets")))
    gen = TypeTreeGenerator(env.objects[0].assets_file.unity_version)
    gen.load_local_dll_folder(args.stubs)
    env.typetree_generator = gen
    level = env.files[next(k for k in env.files if k.endswith("level0"))]
    objects = [o.read() for o in level.objects.values() if o.type.name == "GameObject"]

    for spec in args.roots:
        name, _, depth = spec.partition("@")
        for go in objects:
            if go.m_Name == name:
                print(f"===== {name}")
                if args.parents:
                    print("  parents: " + " <- ".join(parents(go)))
                walk(go, 0, int(depth or 3))


def components(go):
    for comp in go.m_Component:
        yield (comp.component if hasattr(comp, "component") else comp).deref()


def transform(go):
    return next((c.read() for c in components(go) if c.type.name in ("Transform", "RectTransform")), None)


def parents(go):
    chain, t = [], transform(go)
    while t is not None and t.m_Father and t.m_Father.path_id:
        t = t.m_Father.read()
        p = t.m_GameObject.read()
        chain.append(p.m_Name + ("" if p.m_IsActive else "[off]"))
    return chain


def script_name(c) -> str:
    try:
        mb = c.parse_as_object(check_read=False)
        s = mb.m_Script.deref_parse_as_object()
        return f"{s.m_Namespace}.{s.m_ClassName}".lstrip(".")
    except Exception:
        return "?"


def describe(c) -> str:
    if c.type.name == "RectTransform":
        r = c.read()
        v = lambda p: f"({p.x:g},{p.y:g})"
        return (f"Rect pos{v(r.m_AnchoredPosition)} size{v(r.m_SizeDelta)} anchors{v(r.m_AnchorMin)}-{v(r.m_AnchorMax)}"
                f" pivot{v(r.m_Pivot)} scale({r.m_LocalScale.x:g})")
    if c.type.name != "MonoBehaviour":
        return c.type.name
    out = script_name(c)
    try:
        tree = c.read_typetree(check_read=False)
    except Exception as e:
        return f"{out} (unreadable: {e})"
    if "m_text" in tree:
        out += f" text={tree['m_text']!r} size={tree.get('m_fontSize')}"
    if "m_OnClick" in tree:
        calls = []
        for k in tree["m_OnClick"]["m_PersistentCalls"]["m_Calls"]:
            a = k["m_Arguments"]
            calls.append(f"{k['m_MethodName']}({a.get('m_StringArgument') or a.get('m_IntArgument') or a.get('m_BoolArgument')})")
        out += " onClick=" + ";".join(calls)
    if isinstance(tree.get("m_Sprite"), dict) and tree["m_Sprite"].get("m_PathID"):
        out += f" sprite={tree['m_Sprite']['m_PathID']}"
    col = tree.get("m_Color")
    if isinstance(col, dict) and "r" in col:
        out += f" color=({col['r']:.2f},{col['g']:.2f},{col['b']:.2f},{col['a']:.2f})"
    return out


def walk(go, depth: int, max_depth: int) -> None:
    pad = "  " * depth
    print(f"{pad}- {go.m_Name}{'' if go.m_IsActive else ' [off]'}")
    for c in components(go):
        if c.type.name not in ("Transform", "CanvasRenderer"):
            print(f"{pad}    . {describe(c)}")
    t = transform(go)
    if depth < max_depth and t is not None:
        for child in t.m_Children:
            walk(child.read().m_GameObject.read(), depth + 1, max_depth)


if __name__ == "__main__":
    main()
