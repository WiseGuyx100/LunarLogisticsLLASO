#!/usr/bin/env python3
"""LLASO lobby, mission gallery, floor 2 hallway and elevator: generator (Pixel Packers style).

Run: python3 tools/build_lobby.py      (needs Pillow, numpy, scipy, matplotlib)
Writes Textures, Models, Scripts/LobbyLayout.cs and layout_preview.png, then checks the layout.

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
from props import DIO, ENT, F2, LIFT, Z_DOOR, ground

N, S, E, W = 0, 180, 270, 90
GROUPS = ["Elevator", "Entrance", "Lobby", "MissionGallery", "Hallway", "Signs", "Lights", "Hidden"]
# What the elevator cutaway leaves out of its copy of the facility mesh (file coordinates, lo -> hi)
CUTS = [((-24.56, -0.02, 7.34), (-22.54, 9.02, 9.51)), ((-24.56, 3.99, 3.34), (-22.54, 4.36, 7.36)),
        ((-22.64, 4.34, 5.14), (-22.54, 5.47, 7.36)), ((-22.64, 4.34, 9.34), (-22.54, 5.47, 11.88))]
XW, XE = -36.05, -20.45                 # inside faces of both rooms' long walls
HW = -24.65                             # hallway's west wall
LAYOUT = []


def P(group, name, model, X, Y, Z, rot=0, kind="prop", col="mesh", text="", a=0.0, b=0.0, extra=""):
    assert group in GROUPS, group
    e = dict(group=group, name=name, model=model, X=round(X, 4), Y=round(Y, 4), Z=round(Z, 4), rot=rot % 360, kind=kind, col=col,
             text=text, a=a, b=b, extra=extra)
    LAYOUT.append(e)
    return e


def face_to(dx, dz):
    return math.degrees(math.atan2(-dx, dz)) % 360


def light(group, X, Y, Z, a=2.0, b=7.0, extra="white"):
    P("Lights", group + "_Light", "", X, Y, Z, kind="light", col="none", a=a, b=b, extra=extra)


def elevator():
    g = "Elevator"
    P(g, "Shaft", "ElevatorShaft", 0, 0, 0, kind="baked")
    P(g, "Cab", "ElevatorCab", 0, 0, 0, kind="cab")
    x = (LIFT["ox0"] + LIFT["ox1"]) / 2
    for f in (0, 1):
        for k, z in enumerate(Z_DOOR):
            P(g, "Door%d_Panel%d" % (f + 1, k + 1), "ElevatorDoorPanel", x, f * F2 + LIFT["step"] + 0.002 + k * LIFT["door"] / 3, z, N, kind="liftdoor", col="none", a=f, b=k)
        P(g, "Sign_Floor%d" % (f + 1), "Sign_Floor%d" % (f + 1), x - 0.3, f * F2 + LIFT["door"] + 0.30, 9.402, N, col="none")
        P(g, "FloorDisplay_%d" % (f + 1), "FloorDisplay", x + 0.75, f * F2 + LIFT["door"] + 0.50, 9.402, N, kind="display", col="none")
    P(g, "Cable", "ElevatorCable", -23.5, 8.55, 7.86, N, kind="cable", col="none")
    P(g, "BigNumber_1", "BigNumber_1", -24.551, 1.0, 7.9, W, col="none")


def lobby():
    g = "Entrance"
    P(g, "EntranceFrame", "EntranceFrame", 0, 0, 0, kind="baked")
    for s, nm in ((-1, "South"), (1, "North")):
        P(g, "Leaf_" + nm, "EntranceLeaf", ENT["x"] + 0.03, 0, 15 + s * ENT["leaf"] / 2, E, kind="leaf", col="box", a=s)
    P(g, "WelcomeMat", "WelcomeMat", -34.6, 0, 15, W, col="none")
    P("Signs", "Sign_Exit", "Sign_Exit", XW + 0.002, 3.815, 15, E, col="none")

    g = "Lobby"
    P(g, "FloorEmblem", "FloorEmblem", -30.4, 0, 15, W, col="none")
    for k in ("Ring", "Moon", "Pod"):
        P(g, "MoonLamp_" + k, "MoonLamp_" + k, -30.4, 3.998, 15, 0, kind={"Ring": "prop", "Moon": "spin", "Pod": "spin"}[k], col="none", a={"Moon": 5, "Pod": -16}.get(k, 0))
    # reception
    P(g, "ReceptionWall", "ReceptionWall", -30.4, 0, 26.248, S)
    P(g, "ReceptionDesk", "ReceptionDesk", -30.4, 0, 21.4, S)
    P(g, "DeskChair", "DeskChair", -31.35, 0, 22.95, face_to(0.25, -1))
    P(g, "DeskChair", "DeskChair", -29.45, 0, 22.95, face_to(-0.45, -1))
    P(g, "Flag_US", "Flag_US", -34.9, 0, 25.8, S)
    P(g, "Flag_Team", "Flag_Team", -25.3, 0, 25.8, S)
    for z, k in ((20.9, "Rock"), (22.5, "Rocket"), (24.1, "Bag")):
        P(g, "DisplayCase_" + k, "DisplayCase_" + k, XW + 0.5, 0, z, E)
    P(g, "UmbrellaStand", "UmbrellaStand", XW + 0.25, 0, 17.62 + 0.2, E)
    P(g, "Directory", "Directory_1", -27.4, 0, 10.2, N)
    P(g, "RobotCrewWall", "RobotCrewWall", XE - 0.002, 1.0, 20.0, W, col="none")
    P(g, "RecyclingBins", "RecyclingBins", XE - 0.27, 0, 23.1, W)
    P(g, "FireExtinguisher", "FireExtinguisher", XE - 0.002, 0, 24.3, W)
    # lounge
    P(g, "LobbyTV", "LobbyTV", -31.2, 1.35, 3.352, N, kind="flipbook", col="none", text="scr_tv", a=textures.N_TV, b=0.28)
    P(g, "StarRug", "StarRug", -31.2, 0, 6.2, N, col="none")
    P(g, "CoffeeTable", "CoffeeTable", -31.2, 0.016, 6.2, N)
    P(g, "Sofa", "Sofa", -31.2, 0, 8.35, S)
    P(g, "Armchair", "Armchair", -33.85, 0, 6.2, E)
    P(g, "Armchair", "Armchair", -28.55, 0, 6.2, W)
    P(g, "FloorLamp", "FloorLamp", -33.4, 0, 8.3, N)
    P(g, "SideTable", "SideTable", -29.15, 0, 8.3, N)
    P(g, "TallPlant", "TallPlant", XW + 0.45, 0, 3.85, N)
    P(g, "TallPlant", "TallPlant", XW + 0.45, 0, 9.2, N)
    for x in (-33.4, -31.2, -29.0):
        P(g, "Planter", "Planter", x, 0, 10.2, N)
    for z, k in ((5.3, "a"), (7.1, "b")):
        P(g, "Poster_" + k, "Poster_" + k, XW + 0.002, 1.65, z, E, col="none")
    P(g, "WaterStation", "WaterStation", -28.3, 0, 3.352, N)
    P(g, "CoffeeBar", "CoffeeBar", -26.6, 0, 3.352, N)
    P(g, "Poster_c", "Poster_c", -26.6, 2.45, 3.352, N, col="none")
    P("Hidden", "MiniPlush_Mimi", "MiniPlush_Mimi", -35.02, 0.0, 8.98, face_to(1, -0.75), col="none")

    P("Signs", "Sign_MainHall", "Sign_MainHall", -20.95, 3.96, 15, W, col="none")
    P("Signs", "Sign_Gallery", "Sign_Gallery", -22.55, 3.96, 26.7, S, col="none")
    for x, z in ((-33.4, 6.2), (-29.0, 6.2), (-34.2, 13), (-34.2, 17), (-26.4, 13), (-26.4, 17), (-32.6, 21.4), (-28.2, 21.4), (-32.6, 24.4), (-28.2, 24.4), (-23.4, 22)):
        P("Lights", "CeilingPanel", "CeilingPanel", x, 3.998, z, N, col="none")
    for x, z in ((-31.2, 6.2), (-26.0, 7.0), (-30.4, 22.4), (-23.4, 21.5)):
        light("Lobby", x, 3.85, z)
    light("Lobby", -30.4, 3.6, 15, 3.0, 9.0, "warm")


def gallery():
    g = "MissionGallery"
    P(g, "MoonBaseDiorama", "MoonBaseDiorama", 0, 0, 0, kind="baked")
    P(g, "StarCeiling", "StarCeiling", 0, 0, 0, kind="baked", col="none")
    P(g, "HangingEarth", "HangingEarth", -27.9, 3.898, 39.0, N, kind="spin", col="none", a=4)
    # little theatre
    P(g, "FilmScreen", "FilmScreen", -30.6, 0, 29.252, N, kind="flipbook", text="scr_film", a=textures.N_FILM, b=0.22)
    P("Signs", "Sign_Theater", "Sign_Theater", -30.6, 3.42, 29.252, N, col="none")
    for z in (32.6, 34.1):
        for x in (-32.4, -28.8):
            P(g, "FilmBench", "FilmBench", x, 0, z, S)
    for z in (33.5, 39.5):
        P(g, "WindowSeat", "WindowSeat", XW + 0.28, 0, z, E)
    P(g, "MoonRockTable", "MoonRockTable", -25.9, 0, 35.7, E)
    # north half: journey picture, rocket, suit, bag sizes, scale, kids' corner
    P(g, "JourneyWall", "JourneyWall", -30.95, 0.95, 52.248, S, col="none")
    P(g, "RocketModel", "RocketModel", -34.6, 0, 49.9, face_to(0.8, -1))
    P(g, "CTBSizes", "CTBSizes", -29.9, 0, 47.4, S)
    P("Signs", "Sign_CTB", "Sign_CTB", -29.9, 3.96, 47.4, S, col="none")
    P(g, "SpacesuitCase", "SpacesuitCase", -25.45, 0, 46.9, S)
    P(g, "MoonScale", "MoonScale", -21.45, 0, 43.08, S, kind="scale")
    P(g, "KidsTable", "KidsTable", -34.1, 0, 45.6, N)
    P(g, "GiftShelf", "GiftShelf", XW + 0.002, 0, 46.2, E)
    P(g, "Bench", "Bench", XE - 0.27, 0, 33.0, W)
    for z, k in ((31.6, "d"), (34.4, "a")):
        P(g, "Poster_" + k, "Poster_" + k, XE - 0.002, 1.7, z, W, col="none")
    P(g, "TallPlant", "TallPlant", XE - 0.5, 0, 35.7, N)
    P(g, "TallPlant", "TallPlant", XW + 0.5, 0, 29.75, N)
    P(g, "TallPlant", "TallPlant", XW + 0.5, 0, 36.5, N)
    P(g, "RecyclingBins", "RecyclingBins", -26.2, 0, 29.252 + 0.25, N)
    P(g, "FireExtinguisher", "FireExtinguisher", XE - 0.002, 0, 30.0, W)
    P("Hidden", "MiniPlush_Nova", "MiniPlush_Nova", -32.3, ground(-32.3, 39.4) + 0.004, 39.4, face_to(1, -0.35), col="none")
    P("Signs", "Sign_GalleryHall", "Sign_GalleryHall", -20.95, 3.96, 39.0, W, col="none")
    for x, z in ((-23.4, 32.5), (-23.4, 38), (-23.6, 44.5), (-23.6, 50.2), (-32.6, 46.4), (-27.8, 46.4), (-32.6, 50), (-27.8, 50), (-30.6, 35.6)):
        P("Lights", "CeilingPanel", "CeilingPanel", x, 3.998, z, N, col="none")
    for x, z in ((-23.4, 35.5), (-30.0, 49.0), (-23.6, 47.5)):
        light("Gallery", x, 3.85, z)
    light("Gallery", -30.3, 3.8, 40.6, 2.6, 7.0, "cold")
    light("Gallery", -30.6, 3.8, 33.6, 1.0, 6.0, "purple")


def hallway():
    g = "Hallway"
    for (key, _, _), z in zip(textures.ROOMS, (11.9, 16.7, 23.2, 31.2, 45.9, 50.5)):
        P("Signs", "RoomSign_" + key, "RoomSign_" + key, HW + 0.002, F2 + 3.1, z, E, col="none")
    for z, k in ((14.6, "a"), (18.6, "b"), (22.6, "c")):
        P(g, "HallPicture_" + k, "HallPicture_" + k, XE - 0.002, F2 + 1.78, z, W, col="none")
        P(g, "Bench", "Bench", XE - 0.27, F2, z, W)
    for z in (16.6, 20.6, 24.7, 38.35):
        P(g, "Planter", "PlanterShort", XE - 0.23, F2, z, W)
    P(g, "Directory", "Directory_2", HW + 0.17, F2, 14.3, E)
    P(g, "NoticeBoard", "NoticeBoard", HW + 0.002, F2 + 1.6, 20.0, E, col="none")
    P(g, "Telescope", "Telescope", -21.4, F2, 27.75, E)
    P(g, "Stool", "Stool", -21.5, F2, 26.95, E)
    for k in range(textures.N_PHASE):
        P(g, "MoonPhase_%d" % k, "MoonPhase_%d" % k, XE - 0.002, F2 + 2.78, 30.9 + 1.62 * k, W, col="none")
    P(g, "Bench", "Bench", XE - 0.27, F2, 32.6, W)
    P(g, "CrewLockers", "CrewLockers", XE - 0.002, F2, 35.9, W)
    P(g, "WaterFountain", "WaterFountain", XE - 0.002, F2, 39.8, W)
    P(g, "Bench", "Bench", XE - 0.27, F2, 41.9, W)
    P(g, "FireExtinguisher", "FireExtinguisher", HW + 0.002, F2, 29.5, E)
    for z in (14.0, 18.0, 22.0, 32.0, 36.0, 40.0):
        P("Lights", "RingLight", "RingLight_L", -22.6, 8.998, z, N, col="none")
        light("Hallway", -22.6, 8.998 - 1.3, z, 1.8, 7.0, "warm")
    for z in (46.5, 50.0):
        P("Lights", "RingLight", "RingLight_S", -23.6, 8.998, z, N, col="none")
    light("Hallway", -23.6, 8.0, 48.2, 1.8, 7.0, "warm")


def build_layout():
    LAYOUT.clear()
    for f in (elevator, lobby, gallery, hallway):
        f()
    return LAYOUT


# ------------------------------------------------------------------ checks

def facility():
    """The facility's triangles round these rooms, with the elevator cut out. {object name: triangles}"""
    f = np.load(os.path.join(core.HERE, "src", "facility_near.npz"))
    out = []
    for k in f.files:
        T = f[k].astype(float)
        for lo, hi in CUTS:
            T = T[~((T >= np.array(lo)) & (T <= np.array(hi))).all((1, 2))]
        if len(T):
            out.append(("fac:" + k, T))
    return out


def allowed(a, b):
    if a.startswith("fac:") and b.startswith("fac:"):
        return True
    if "WelcomeMat" in (a, b) and "fac:" in a + b:        # lies over the painted stripe
        return True
    if a.startswith("MoonLamp") and b.startswith("MoonLamp") or {a, b} == {"Shaft", "Cable"}:      # hang on each other
        return a != b
    if a == b:
        return a in ("Shaft", "Cab")
    return False


ROBOTS = {"Echo": (1.82, 2.50, 1.06), "Hotel": (1.47, 2.06, 2.82), "Charlie": (1.52, 2.34, 1.91), "Delta": (1.57, 1.62, 0.58)}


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
    v = lambda p: "new Vector3(%.3ff, %.3ff, %.3ff)" % p
    out = ["// Generated by tools/build_lobby.py. Edit the Python script and run it again.",
           "// Positions are in the facility's Unity-local frame (OBJ x negated, metres). rotY = Unity yaw of the prop's front (+Z).",
           "using UnityEngine;", "", "namespace LLASO.Lobby", "{", "    public static class LobbyLayout", "    {",
           "        public struct Placement", "        {", "            public string group, name, model, kind, col, text, extra;",
           "            public Vector3 position;", "            public float rotY, a, b;", "        }", "",
           "        public static readonly string[] Groups = { " + ", ".join(q(g) for g in GROUPS) + " };", "",
           "        // The old elevator, its doors and the bits of floor and railing in the way: left out of the facility copy.",
           "        public static readonly Vector3[] CutMin =", "        {"]
    out += ["            %s," % v((-hi[0], lo[1], lo[2])) for lo, hi in CUTS]
    out += ["        };", "        public static readonly Vector3[] CutMax =", "        {"]
    out += ["            %s," % v((-lo[0], hi[1], hi[2])) for lo, hi in CUTS]
    out += ["        };", "",
            "        public const float FloorHeight = %.3ff, DoorHeight = %.3ff, CabFloor = %.3ff;" % (F2, LIFT["door"], LIFT["step"]),
            "        public static readonly Vector3 CabMin = %s;" % v((-LIFT["x1"], 0.0, LIFT["z0"])),
            "        public static readonly Vector3 CabMax = %s;" % v((-LIFT["x0"], 3.0, LIFT["z1"])),
            "        public static readonly Vector3 DoorMin = %s;" % v((-LIFT["ox1"], LIFT["step"], Z_DOOR[0] - 0.02)),
            "        public static readonly Vector3 DoorMax = %s;" % v((-LIFT["ox0"], LIFT["door"], Z_DOOR[2] + 0.02)),
            "        public const float RobotStop = %.3ff;       // robots' round colliders stop here, so their longer bodies stay inside" % 6.93, "",
            "        public static readonly Placement[] Placements = new Placement[]", "        {"]
    for e in L:
        out.append("            new Placement { group = %s, name = %s, model = %s, kind = %s, col = %s, text = %s, extra = %s, "
                   "position = new Vector3(%.4ff, %.4ff, %.4ff), rotY = %.1ff, a = %.3ff, b = %.3ff }," % (
                       q(e["group"]), q(e["name"]), q(e["model"]), q(e["kind"]), q(e["col"]), q(e["text"]), q(e["extra"]),
                       -e["X"] + 0.0, e["Y"], e["Z"], e["rot"], e["a"], e["b"]))
    out += ["        };", "    }", "}", ""]
    with open(os.path.join(SCRIPT_DIR, "LobbyLayout.cs"), "w") as fh:
        fh.write("\n".join(out))


def generate():
    for d in (TEX_DIR, MODEL_DIR, SCRIPT_DIR):
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            if d != SCRIPT_DIR and f.endswith((".png", ".obj", ".mtl")):
                os.remove(os.path.join(d, f))
    textures.make_textures()
    models = {m.name: m for m in props.baked() + props.build_props()}
    L = build_layout()
    used = {e["model"] for e in L if e["model"]}
    if set(models) - used:
        print("not placed:", sorted(set(models) - used))
    for nm in sorted(used):
        models[nm].write(os.path.join(MODEL_DIR, nm + ".obj"))
    tex = {MATERIALS[g] for nm in used for g in models[nm].groups}
    tex |= {t for t in MATERIALS.values() if t and ("scr_tv_" in t or "scr_film_" in t)}
    for f in os.listdir(TEX_DIR):
        if f[:-4] not in tex:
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
    probs = ["%s: %s / %s near %s" % (k[0], k[1], k[2], np.round(v, 2).tolist()) for k, v in sorted(clash_check(objs + fac, allowed).items())]
    import route_check
    probs += route_check.run(objs + fac)
    for p in probs:
        print("CHECK", p)
    print("checks passed" if not probs else "%d problems" % len(probs))
    import preview
    preview.draw(models, L, fac)


if __name__ == "__main__":
    sys.dont_write_bytecode = True
    main()
