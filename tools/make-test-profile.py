#!/usr/bin/env python3
"""Create a separate SPT test profile with a stash laid out for the tag-routing checklist.

Copies a source profile (progress, traders, hideout, equipment), gives the copy fresh ids and a
new username, empties its stash, and fills it with tagged and untagged cases, keys, meds,
grenades and a pistol (docs/notes/tag-routing-checklist.md).

The source profile is only read, never written. Restart the SPT server afterwards: it loads
profiles at startup.

Usage:
  python3 tools/make-test-profile.py --spt <SPT root> [--source <profile id>] [--name StashSortTest] [--replace]
"""
import argparse
import copy
import glob
import json
import os
import random
import sys
import time

STASH_GRID = "hideout"

# Templates (verified against SPT 4.1 items.json).
DOCUMENTS = "590c60fc86f77412b13fddcf"
KEY_TOOL = "59fafd4b86f7745ca07e1232"
KEY_CASE = "67d3ed3271c17ff82e0a5b0b"
MEDICINE = "5aafbcd986f7745e590fff23"
ITEM_CASE = "59fb042886f7746c5005a7b2"
WEAPON_CASE = "59fb023c86f7746d0d4b423c"
GRENADE_CASE = "5e2af55f86f7746d4159f07c"
TRANSFORMER = "56e33680d2720be2748b4576"
SLING_BAG = "5ab8f04f86f774585f4237d8"
LEDX = "5c0530ee86f774697952d952"
SALEWA = "544fb45d4bdc2dee738b4568"
AI2 = "5755356824597772cb798962"
F1 = "5710c24ad2720bc3458b45a3"
GLOCK17 = "5a7ae0c351dfba0017554310"

CUS_118 = "5672c92d4bdc2d180f8b4567"
CUS_306 = "5780cda02459777b272ede61"
CUS_315 = "5780cf692459777de4559321"
CUS_308 = "5780cf722459777a5108b9a1"
CUS_314 = "5780cf7f2459777de4559322"
CUS_214 = "5780cf942459777df90dcb72"
INT_OLI_ADMIN = "5ad5ccd186f774446d5706e9"
INT_OLI_LOGI = "5ad5cfbd86f7742c825d6104"
INT_OLI_UTIL = "5ad5d20586f77449be26d877"
WOODS_ZB014 = "591afe0186f77431bd616a11"
WOODS_PUMP = "57a349b2245977762b199ec7"
FACTORY_EXIT = "5448ba0b4bdc2d02308b456c"

# (template, tag or None, (x, y) on the stash, [(child template, x, y)] in the case's "main" grid)
# Reading order matters: the Guns case sits before the Grenades case.
CONTAINERS = [
    (DOCUMENTS, "Customs", (0, 0), []),
    (DOCUMENTS, "Interchange", (1, 0), [(CUS_306, 0, 0), (CUS_315, 1, 0)]),
    (DOCUMENTS, None, (2, 0), [(CUS_118, 0, 0)]),
    (DOCUMENTS, "Containers", (3, 0), []),
    (KEY_TOOL, None, (4, 0), [(CUS_308, 0, 0), (INT_OLI_ADMIN, 1, 0), (WOODS_ZB014, 2, 0)]),
    (KEY_TOOL, None, (5, 0), [(CUS_214, 0, 0)]),
    (KEY_TOOL, "Sell", (6, 0), []),
    (KEY_CASE, "Keys", (7, 0), []),
    (MEDICINE, "Meds", (0, 2), []),
    (MEDICINE, None, (3, 2), [(AI2, 0, 0), (AI2, 1, 0)]),
    (TRANSFORMER, None, (6, 2), [(CUS_314, 0, 0)]),
    (WEAPON_CASE, "Guns", (0, 5), []),
    (GRENADE_CASE, "Grenades", (5, 5), []),
    (ITEM_CASE, "?ledx", (0, 8), []),
    (ITEM_CASE, None, (4, 8), [(LEDX, 0, 0)]),
    (SLING_BAG, "Woods", (0, 12), [(CUS_314, 0, 0)]),
]

# Loose items: (template, x, y)
LOOSE = [
    (CUS_314, 0, 16), (CUS_118, 1, 16), (CUS_306, 2, 16),
    (INT_OLI_LOGI, 3, 16), (INT_OLI_UTIL, 4, 16),
    (WOODS_PUMP, 5, 16), (FACTORY_EXIT, 6, 16),
    (LEDX, 7, 16), (AI2, 8, 16), (SALEWA, 9, 16),
    (F1, 0, 18), (F1, 1, 18), (F1, 2, 18),
]
GLOCK_AT = (4, 18)  # a copy of the source profile's Glock 17 if it has one, else skipped


def fail(msg):
    print("make-test-profile: " + msg, file=sys.stderr)
    sys.exit(1)


_counter = random.randint(0, 0xFFFFFF)


def new_id():
    global _counter
    _counter = (_counter + 1) & 0xFFFFFF
    return "%08x%010x%06x" % (int(time.time()), random.getrandbits(40), _counter)


def remap(obj, mapping):
    if isinstance(obj, dict):
        return {mapping.get(k, k): remap(v, mapping) for k, v in obj.items()}
    if isinstance(obj, list):
        return [remap(v, mapping) for v in obj]
    if isinstance(obj, str):
        return mapping.get(obj, obj)
    return obj


def descendants(items, root_id):
    children = {}
    for it in items:
        children.setdefault(it.get("parentId"), []).append(it)
    out, stack = [], [root_id]
    while stack:
        for child in children.get(stack.pop(), []):
            out.append(child)
            stack.append(child["_id"])
    return out


def item(tpl, parent, slot, x, y, tag=None):
    upd = {"SpawnedInSession": False}
    if tag:
        upd["Tag"] = {"Color": 0, "Name": tag}
    return {"_id": new_id(), "_tpl": tpl, "parentId": parent, "slotId": slot,
            "location": {"x": x, "y": y, "r": "Horizontal"}, "upd": upd}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True, help="SPT root (folder containing SPT_Runtime)")
    ap.add_argument("--source", help="profile id to copy (default: the only other profile)")
    ap.add_argument("--name", default="StashSortTest")
    ap.add_argument("--replace", action="store_true", help="replace an existing profile with this name")
    ap.add_argument("--out", help="write here instead of the profiles folder (dry run)")
    args = ap.parse_args()

    profiles_dir = os.path.join(args.spt, "SPT_Runtime", "user", "profiles")
    db = os.path.join(args.spt, "SPT_Runtime", "SPT_Data", "database")
    with open(os.path.join(db, "templates", "items.json"), encoding="utf-8") as f:
        templates = json.load(f)

    profiles = {}
    for path in glob.glob(os.path.join(profiles_dir, "*.json")):
        with open(path, encoding="utf-8") as f:
            profiles[path] = json.load(f)
    existing = [p for p, d in profiles.items() if d.get("info", {}).get("username") == args.name]
    if existing and not args.replace:
        fail("a profile named %s already exists (%s); pass --replace to rebuild it" % (args.name, existing[0]))
    sources = [(p, d) for p, d in profiles.items() if p not in existing
               and (args.source is None or d.get("info", {}).get("id") == args.source)]
    if len(sources) != 1:
        fail("pick the source profile with --source <id>; candidates: %s"
             % [d.get("info", {}).get("id") for _, d in sources])
    source_path, source = sources[0]
    if source_path in existing:
        fail("refusing to use the test profile as its own source")

    prof = copy.deepcopy(source)
    pmc = prof["characters"]["pmc"]
    scav = prof["characters"].get("scav") or {}

    # Fresh ids for the profile and every item instance, applied everywhere they appear.
    old = {prof["info"]["id"], prof["info"].get("scavId"), pmc.get("_id"), pmc.get("savage"),
           pmc.get("sessionId"), scav.get("_id"), scav.get("sessionId")}
    for ch in (pmc, scav):
        for it in (ch.get("Inventory") or {}).get("items", []):
            old.add(it["_id"])
    old.discard(None)
    mapping = {o: new_id() for o in old}
    prof = remap(prof, mapping)
    pmc = prof["characters"]["pmc"]

    taken_aids = {d.get("info", {}).get("aid") for d in profiles.values()}
    aid = random.randint(1000000, 9999999)
    while aid in taken_aids:
        aid = random.randint(1000000, 9999999)
    prof["info"]["username"] = args.name
    prof["info"]["aid"] = aid
    for ch in prof["characters"].values():
        if isinstance(ch, dict):
            ch["aid"] = aid
    pmc["Info"]["Nickname"] = args.name
    pmc["Info"]["LowerNickname"] = args.name.lower()

    inv = pmc["Inventory"]
    stash_id = inv["stash"]
    items = inv["items"]

    # Keep a copy of the source's Glock 17 (with its parts) for the Guns tag.
    glock = next((it for it in items if it["_tpl"] == GLOCK17 and it.get("parentId") == stash_id), None)
    glock_tree = [glock] + descendants(items, glock["_id"]) if glock else []

    # Empty the stash.
    removed = {it["_id"] for it in descendants(items, stash_id)}
    items[:] = [it for it in items if it["_id"] not in removed]
    inv["favoriteItems"] = []
    pmc["InsuredItems"] = [i for i in pmc.get("InsuredItems", []) if i.get("itemId") not in removed]

    for tpl, tag, (x, y), contents in CONTAINERS:
        if tpl not in templates:
            fail("unknown template " + tpl)
        case = item(tpl, stash_id, STASH_GRID, x, y, tag)
        items.append(case)
        for child_tpl, cx, cy in contents:
            items.append(item(child_tpl, case["_id"], "main", cx, cy))
    for tpl, x, y in LOOSE:
        if tpl not in templates:
            fail("unknown template " + tpl)
        items.append(item(tpl, stash_id, STASH_GRID, x, y))
    if glock_tree:
        ids = {it["_id"]: new_id() for it in glock_tree}
        for it in glock_tree:
            it = remap(copy.deepcopy(it), ids)
            if it["_id"] == ids[glock["_id"]]:
                it["parentId"] = stash_id
                it["slotId"] = STASH_GRID
                it["location"] = {"x": GLOCK_AT[0], "y": GLOCK_AT[1], "r": "Horizontal"}
            items.append(it)

    out = args.out or os.path.join(profiles_dir, prof["info"]["id"] + ".json")
    if os.path.abspath(out) == os.path.abspath(source_path):
        fail("refusing to overwrite the source profile")
    with open(out, "w", encoding="utf-8") as f:
        json.dump(prof, f, indent=2)
    if not args.out:
        for path in existing:  # the old test profile (same username), only with --replace
            os.remove(path)
            print("removed old test profile " + path)
    print("wrote %s (username %s, %d stash items%s)" % (
        out, args.name, len(descendants(items, stash_id)), "" if glock_tree else ", no Glock 17 found"))


if __name__ == "__main__":
    main()
