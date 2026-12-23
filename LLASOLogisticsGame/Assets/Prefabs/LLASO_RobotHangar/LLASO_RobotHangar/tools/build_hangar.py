#!/usr/bin/env python3
"""LLASO robot hangar: generator (Pixel Packers style).

Run: python3 tools/build_hangar.py      (needs Pillow, numpy, scipy, matplotlib)
Writes Textures, Models, Scripts/HangarLayout.cs and layout_preview.png, then checks the layout.

Placements are in the facility's file coordinates (metres). Yaw: 0 = front faces file +Z, 180 = -Z, 270 = +X, 90 = -X.
(Unity-local x = -file X.)
"""
import sys

import numpy as np

import core
import props
import textures
from checks import clash_check, place, tris_of
from core import *  # noqa: F401,F403
from props import BATT, BAY_W, BAY_Z0, BOOTH, CEIL, DECK, FOX_X, WALL_E, WALL_N, WALL_S, WALL_W

N, S, E, W = 0, 180, 270, 90
GROUPS = ["ChargingBays", "Power", "ControlDesk", "RepairDock", "Workshop", "Upgrades", "PaintAndDressUp", "ObservationDeck", "FloorPaint", "Signs", "Safety", "Lights", "Hidden", "RobotSpots"]
BAYS = ["Hotel", "Echo", "Charlie", "Delta"]                         # south to north, so the quick little one is nearest the door
# robot size in GameTest: width, how far it reaches behind and in front of its pivot, height (measured from the team's models)
BODY = {"Delta": (1.57, .80, .83, .58), "Charlie": (1.53, .86, 1.49, 1.91), "Echo": (1.84, 1.22, 1.28, 1.06), "Hotel": (1.47, .92, 1.14, 2.82), "Foxtrot": (3.08, 2.70, 4.20, 4.34)}
TURN, DOCK_Z = (33.4, 36.2), 38.4
LAYOUT = []


def P(group, name, model, X, Y, Z, rot=0, kind="prop", col="mesh", a=0.0, b=0.0, extra=""):
    assert group in GROUPS, group
    e = dict(group=group, name=name, model=model, X=round(X, 4), Y=round(Y, 4), Z=round(Z, 4), rot=rot % 360, kind=kind, col=col, a=a, b=b, extra=extra)
    LAYOUT.append(e)
    return e


def face_to(dx, dz):
    return math.degrees(math.atan2(-dx, dz)) % 360


def spot(name, X, Z, rot, robot=""):
    P("RobotSpots", name, "", X, 0, Z, rot, kind="spot" if robot else "point", col="none", extra=robot)


def bays():
    g = "ChargingBays"
    for i, r in enumerate(BAYS):
        z = BAY_Z0 + (i + .5) * BAY_W
        P(g, "Charger_" + r, "Charger_" + r, WALL_E - .002, 0, z, W)
        P(g, "BayFloor_" + r, "BayFloor_" + r, WALL_E, 0, z, W, col="none")
        P("Signs", "BaySign_" + r, "BaySign_" + r, WALL_E - .002, 3.40, z, W, col="none")
        P(g, "Poster_" + r, "Poster_" + r, WALL_E - .002, 1.75, z - 1.42, W, col="none")
        spot("Spot_" + r, WALL_E - .94 - BODY[r][1], z, W, r)
    for i in range(5):
        P(g, "BayDivider", "BayDivider", WALL_E - .002, 0, BAY_Z0 + i * BAY_W, W)
    P(g, "Charger_Foxtrot", "Charger_Foxtrot", FOX_X, 0, WALL_S + .002, N)
    P(g, "BayFloor_Foxtrot", "BayFloor_Foxtrot", FOX_X, 0, WALL_S, N, col="none")
    P("Signs", "BaySign_Foxtrot", "BaySign_Foxtrot", FOX_X, 3.50, WALL_S + .002, N, col="none")
    P(g, "Poster_Foxtrot", "Poster_Foxtrot", FOX_X + 2.35, 1.75, WALL_S + .002, N, col="none")
    spot("Spot_Foxtrot", FOX_X, WALL_S + 1.12 + BODY["Foxtrot"][1], N, "Foxtrot;Foxtrott")
    P("Power", "CableTray", "CableTray", 0, 0, 0, kind="baked", col="none")
    P("Power", "PowerCabinets", "PowerCabinets", 31.4, 0, WALL_S + .002, N)
    P("Power", "BatteryRack", "BatteryRack", WALL_W + .002, 0, 9.9, E)
    i, r = BATT["empty"]
    lx = -BATT["n"] * BATT["pitch"] / 2 + (i + .5) * BATT["pitch"]
    P("Hidden", "MiniPlush_Tinka", "MiniPlush_Tinka", WALL_W + .44, BATT["rows"][r] - .018, 9.9 + lx, E, col="none")
    P("Signs", "Mural_Charge", "Mural_Charge", 29.9, 5.35, WALL_S + .002, N, col="none")


def control():
    g = "ControlDesk"
    P(g, "CrewScreens", "CrewScreens", WALL_E - .002, 2.35, 27.0, W, col="none")
    P(g, "FleetDesk", "FleetDesk", 35.75, 0, 27.0, W)
    P(g, "DeskChair", "DeskChair", 34.72, 0, 25.55, face_to(1, .2))
    P(g, "DeskChair", "DeskChair", 34.62, 0, 28.35, face_to(1, -.35))
    P("FloorPaint", "FloorEmblem", "FloorEmblem", 31.0, 0, 27.0, W, col="none")
    P("FloorPaint", "HangarFloorPaint", "HangarFloorPaint", 0, 0, 0, kind="baked", col="none")
    for z, r in ((22.502, N), (31.498, S)):
        P("Signs", "Sign_Hangar", "Sign_Hangar", 19.4, 1.75, z, r, col="none")


def repair():
    g = "RepairDock"
    P(g, "RepairDock", "RepairDock", FOX_X, 0, DOCK_Z, S)
    P(g, "RepairDockFloor", "RepairDockFloor", FOX_X, 0, DOCK_Z, S, col="none")
    P(g, "FloorJack", "FloorJack", 29.75, 0, 40.4, face_to(-1, .3))
    P(g, "TrafficCone", "TrafficCone", 29.45, 0, 34.2, N)
    P(g, "TrafficCone", "TrafficCone", 29.60, 0, 42.6, 20)
    spot("Point_Repair", FOX_X, DOCK_Z, N)
    g = "Workshop"
    P(g, "Workbench", "Workbench", WALL_W + .002, 0, 33.75, E)
    P(g, "Workbench", "Workbench", WALL_W + .002, 0, 36.25, E)
    P(g, "ToolChest", "ToolChest", WALL_W + .30, 0, 38.05, E)
    P(g, "PartsRack", "PartsRack", WALL_W + .002, 0, 39.95, E)
    P(g, "WheelRack", "WheelRack", WALL_W + .002, 0, 42.55, E)
    P(g, "WeldingCart", "WeldingCart", WALL_W + .50, 0, 44.45, E)
    P(g, "Stool", "Stool", 23.45, 0, 36.2, N)
    P("Signs", "Mural_Crew", "Mural_Crew", 29.9, 5.40, WALL_N - .002, S, col="none")


def upgrades():
    g = "Upgrades"
    x, z = TURN
    P(g, "UpgradeTurntable", "UpgradeTurntable", x, 0, z, N, col="none")
    P(g, "UpgradeRing", "UpgradeRing", x, CEIL - .002, z, N, col="none")
    P(g, "UpgradeConsole", "UpgradeConsole", 30.75, 0, 33.55, face_to(-1, -1))
    P(g, "ModuleWall", "ModuleWall", WALL_E - .002, 0, 36.6, W)
    P(g, "HoloPod", "HoloPod", 36.75, 0, 32.55, W)
    P(g, "Hologram", "Hologram", 36.75, 1.25, 32.55, W, kind="spin", col="none", a=24)
    spot("Point_Upgrade", x, z, N)


def paint():
    g = "PaintAndDressUp"
    P(g, "PaintBooth", "PaintBooth", WALL_E - .05 - BOOTH["w"] / 2, 0, WALL_N - .002, S)
    P(g, "PaintShelf", "PaintShelf", 30.42, 0, WALL_N - .002, S)
    P(g, "DressUpWall", "DressUpWall", 27.65, 0, WALL_N - .002, S)
    P(g, "ShellRack", "ShellRack", 24.35, 0, WALL_N - .002, S)
    spot("Point_Paint", WALL_E - .05 - BOOTH["w"] / 2, WALL_N - 2.1, N)


def deck():
    g, y, x = "ObservationDeck", DECK["y"], WALL_W
    P(g, "ObservationDeck", "ObservationDeck", 0, 0, 0, kind="baked")
    P(g, "Sofa", "Sofa", x + .50, y, 28.6, E)
    P(g, "SideTable", "SideTable", x + .34, y, 27.1, E)
    P(g, "TallPlant", "TallPlant", x + .42, y, 33.95, N)
    P(g, "TallPlant", "TallPlant", x + .42, y, 26.2, N)
    P(g, "DeckDesk", "DeckDesk", DECK["x1"] - .32, y, 23.2, W)
    P(g, "Stool", "Stool", DECK["x1"] - .85, y, 22.9, N)
    P(g, "Stool", "Stool", DECK["x1"] - .85, y, 23.6, N)
    P("Signs", "Poster_Month", "Poster_Month", x + .002, y + 1.75, 31.3, E, col="none")
    P("Signs", "Sign_Deck", "Sign_Deck", x + .002, 2.35, 12.55, E, col="none")


def safety():
    g = "Safety"
    P(g, "FireExtinguisher", "FireExtinguisher", WALL_W + .002, 0, 31.95, E)
    P(g, "FireExtinguisher", "FireExtinguisher", WALL_E - .002, 0, 22.62 + .35, W)
    P(g, "RecyclingBins", "RecyclingBins", 33.62, 0, WALL_S + .27, N)
    for bx, bz in ((24.95, 22.05), (24.95, 31.95)):
        P(g, "Bollard", "Bollard", bx, 0, bz, N)
    for bx in (27.0, 34.8):
        for bz in (10.5, 17.0, 23.5, 30.5, 42.5):
            P("Lights", "HighBay", "HighBay", bx, CEIL - .002, bz, N, col="none")
            P("Lights", "HighBay_Light", "", bx, CEIL - .75, bz, kind="light", col="none", a=3.2, b=13.0, extra="white")
    P("Lights", "HighBay", "HighBay", 27.0, CEIL - .002, 36.5, N, col="none")
    P("Lights", "Upgrade_Light", "", TURN[0], 4.9, TURN[1], kind="light", col="none", a=2.4, b=7.0, extra="cold")
    P("Lights", "Booth_Light", "", 34.4, 3.8, 44.4, kind="light", col="none", a=2.0, b=6.0, extra="white")
    P("Lights", "Deck_Light", "", 23.5, 4.05, 27.0, kind="light", col="none", a=1.6, b=6.0, extra="white")
    for z in (13.8, 40.3):
        P("Lights", "CeilingFan", "CeilingFan", 30.9, CEIL - .002, z, N, kind="spin", col="none", a=60)


def build_layout():
    LAYOUT.clear()
    for f in (bays, control, repair, upgrades, paint, deck, safety):
        f()
    return LAYOUT


# ------------------------------------------------------------------ checks

def facility():
    f = np.load(os.path.join(core.HERE, "src", "facility_near.npz"))
    return [("fac:" + k, f[k].astype(float)) for k in f.files]


FLAT = ("HangarFloorPaint", "FloorEmblem", "RepairDockFloor", "UpgradeTurntable")
flat = lambda n: n in FLAT or n.startswith("BayFloor")


def allowed(a, b):
    if a.startswith("fac:") and b.startswith("fac:"):
        return True
    if a == b:
        return a.startswith("MiniPlush")                 # hair on hair in the same colour: nothing to see
    if (flat(a) or flat(b)) and not (flat(a) and flat(b)) and "fac:" not in a + b:      # things may stand on painted floor
        return True
    if "FleetDesk" in (a, b) and "fac:" in a + b:                                       # stands over the facility's painted stripe (1 cm)
        return True
    return False


ROBOTS = {k: (w, r + f, h) for k, (w, r, f, h) in BODY.items()}


def bay_fit():
    """Does each robot stand inside its bay with room all round and its back just off the contacts?"""
    out = []
    for e in LAYOUT:
        if e["kind"] != "spot":
            continue
        r = e["extra"].split(";")[0]
        w, back, front, h = BODY[r]
        big = r == "Foxtrot"
        room = (4.6 if big else BAY_W - .15) - w
        length = 8.63 if big else 4.27
        gap = (e["Z"] - WALL_S if big else WALL_E - e["X"]) - back
        over = gap + back + front - length
        print("%-8s %.2f x %.2f x %.2f m: %.2f m free on each side, back %.2f m from the wall, %.2f m to spare in front" % (r, w, back + front, h, room / 2, gap, -over))
        if room / 2 < .3 or over > 0:
            out.append("%s doesn't fit its bay" % r)
    return out


# ------------------------------------------------------------------ files

def write_mtl():
    lines = []
    for mat, tex in sorted(MATERIALS.items()):
        if tex:
            lines += ["newmtl " + mat, "Ka 1 1 1", "Kd 1 1 1", "Ks 0 0 0", "map_Kd ../Textures/%s.png" % tex, ""]
    with open(os.path.join(MODEL_DIR, MTL_NAME), "w") as fh:
        fh.write("\n".join(lines))


def write_cs(L):
    q = lambda s: '"' + s.replace('"', '\\"') + '"'
    out = ["// Generated by tools/build_hangar.py. Edit the Python script and run it again.",
           "// Positions are in the facility's Unity-local frame (OBJ x negated, metres). rotY = Unity yaw of the prop's front (+Z).",
           "using UnityEngine;", "", "namespace LLASO.RobotHangar", "{", "    public static class HangarLayout", "    {",
           "        public struct Placement", "        {", "            public string group, name, model, kind, col, extra;",
           "            public Vector3 position;", "            public float rotY, a, b;", "        }", "",
           "        public static readonly string[] Groups = { " + ", ".join(q(g) for g in GROUPS) + " };", "",
           "        public static readonly Placement[] Placements = new Placement[]", "        {"]
    for e in L:
        out.append("            new Placement { group = %s, name = %s, model = %s, kind = %s, col = %s, extra = %s, "
                   "position = new Vector3(%.4ff, %.4ff, %.4ff), rotY = %.1ff, a = %.3ff, b = %.3ff }," % (
                       q(e["group"]), q(e["name"]), q(e["model"]), q(e["kind"]), q(e["col"]), q(e["extra"]),
                       -e["X"] + 0.0, e["Y"], e["Z"], e["rot"], e["a"], e["b"]))
    out += ["        };", "    }", "}", ""]
    with open(os.path.join(SCRIPT_DIR, "HangarLayout.cs"), "w") as fh:
        fh.write("\n".join(out))


def generate():
    for d in (TEX_DIR, MODEL_DIR, SCRIPT_DIR):
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            if d != SCRIPT_DIR and f.endswith((".png", ".obj", ".mtl")):
                os.remove(os.path.join(d, f))
    textures.make_textures()
    models = {m.name: m for m in props.build_all()}
    L = build_layout()
    used = {e["model"] for e in L if e["model"]}
    if set(models) - used:
        print("not placed:", sorted(set(models) - used))
    for nm in sorted(used):
        models[nm].write(os.path.join(MODEL_DIR, nm + ".obj"))
    tex = {MATERIALS[g] for nm in used for g in models[nm].groups}
    for f in os.listdir(TEX_DIR):
        if f.endswith(".png") and f[:-4] not in tex:
            os.remove(os.path.join(TEX_DIR, f))
    for k in [k for k, v in MATERIALS.items() if v not in tex]:
        del MATERIALS[k]
    write_mtl()
    write_cs(L)
    return models, L


def placed(models, L):
    return [(e["name"], place(tris_of(models[e["model"]]), e)) for e in L if e["model"]]


def main():
    models, L = generate()
    objs = placed(models, L)
    print("%d models, %d placements, %d materials, %d triangles" % (
        len({e["model"] for e in L if e["model"]}), len(L), len(MATERIALS), sum(len(t) for _, t in objs)))
    fac = facility()
    probs = bay_fit()
    probs += ["%s: %s / %s near %s" % (k[0], k[1], k[2], np.round(v, 2).tolist()) for k, v in sorted(clash_check(objs + fac, allowed).items())]
    if "--fast" not in sys.argv:
        import route_check
        probs += route_check.run(objs + fac)
    for p in probs:
        print("CHECK", p)
    print("checks passed" if not probs else "%d problems" % len(probs))
    if "--fast" not in sys.argv:
        import preview
        preview.draw(models, L, fac)


if __name__ == "__main__":
    sys.dont_write_bytecode = True
    main()
