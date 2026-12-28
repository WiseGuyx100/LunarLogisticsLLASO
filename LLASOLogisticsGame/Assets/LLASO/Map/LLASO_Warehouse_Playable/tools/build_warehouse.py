#!/usr/bin/env python3
"""LLASO warehouse remake: generator (Pixel Packers style).

Same building outside as LLASO_Warehouse_v2, new inside, laid out as the four steps of the new gameplay:
  ORDER (4 truck lanes) -> INSPECT (one belt through Alpha) -> STORE (red / cold) -> PACK (CTB, Bravo) -> facility

Run: python3 tools/build_warehouse.py      (needs Pillow, numpy, matplotlib)
Writes Textures, Models, Scripts/WarehouseLayout.cs and layout_preview.png, then checks the layout.

Placements are in LLASO_Warehouse.obj file coordinates (metres): +X = CTB side, -Z = docks, Z -0.25 = facility end face.
Yaw: 0 = front faces file +Z, 180 = file -Z, 270 = file +X, 90 = file -X.   (Unity-local x = -file X)
"""
import json
import sys

import numpy as np

import core
import props
import shell
import textures
from core import *  # noqa: F401,F403
from props import BELT_TOP, CTB_SHELF_LEVELS, LEN_A, LEN_B, RACK_LEVELS

N, S, E, W = 0, 180, 270, 90
GROUPS = ["Building", "ColdRoom", "Lanes", "MainBelt", "RedLine", "ColdLine", "PackingLine", "RedStore", "ColdStore", "CTBSupply",
          "PackingArea", "LoadingArea", "InspectArea", "CraneAndRails", "Signs", "Safety", "Lights", "RobotSpots", "BeltPaths"]
SHELL_GROUP = {"LLASO_WH2_ColdRoom": "ColdRoom", "LLASO_WH2_CraneRunway": "CraneAndRails"}
LINE_Z = -25.73                     # the belt that collects all four lanes
SORT_Z = -19.63                     # where red and cold split
ALPHA_Z = -22.68
PACK_Z = -3.3
BRAVO_X = 6.3
PICK_X = 0.53 + 0.6          # middle of the red and blue pickup stations
CTB = {"WASTE-02": ("0.5 CTB", .248, .235, .425), "CREW-02": ("1.0 CTB", .502, .248, .425), "MED-01": ("1.0 CTB", .502, .248, .425),
       "SCI-01": ("1.0 CTB", .502, .248, .425), "EVA-05": ("1.0 CTB", .502, .248, .425), "CREW-01": ("2.0 CTB", .502, .502, .425),
       "EMER-01": ("2.0 CTB", .502, .502, .425), "MAINT-01": ("2.0 CTB", .502, .502, .425), "EVA-04": ("2.0 CTB", .502, .502, .425),
       "FOOD-01": ("3.0 CTB", .749, .502, .425), "EVA-02": ("4.0 CTB", .897, .533, .508), "WATER-01": ("WATER BAG", .75, .5, .52),
       "COLD-01": ("COLD LOCKER", .516, .274, .544), "GAS-01": ("GAS TANK", .55, 1.24, .55), "GAS-03": ("GAS TANK", .55, 1.24, .55),
       "EVA-01": ("SPACESUIT", .6, 1.1, .48)}
CTB_COL = {"WATER": (51, 140, 230), "GAS": (140, 115, 230), "CREW": (230, 204, 64), "MED": (242, 242, 242), "WASTE": (115, 102, 77),
           "EMER": (230, 38, 38), "EVA": (217, 64, 128), "MAINT": (140, 148, 158), "SCI": (51, 166, 158), "COLD": (51, 166, 158), "FOOD": (230, 140, 51)}

SIX, FLAT = (.897, .533, .819), (.85, .248, .502)      # models from tools/make_ctb.py: width, height, depth
SIX_CUT, LID_OFF = 0.408, 1.05                          # lid seam height, how far the open crate's lid lies next to it

LAYOUT = []


def P(group, name, model, X, Y, Z, rot=0, kind="prop", col="mesh", text="", a=0.0, b=0.0, extra=""):
    assert group in GROUPS, group
    e = dict(group=group, name=name, model=model, X=round(X, 4), Y=round(Y, 4), Z=round(Z, 4), rot=rot % 360, kind=kind, col=col,
             text=text, a=a, b=b, extra=extra)
    LAYOUT.append(e)
    return e


def rot_xz(lx, lz, rot):
    th = math.radians(rot)
    return lx * math.cos(th) + lz * math.sin(th), -lx * math.sin(th) + lz * math.cos(th)


def at(e, lx, ly, lz):
    """Local point of a placed prop -> file coordinates."""
    ux, uz = rot_xz(lx, lz, e["rot"])
    return e["X"] - ux, e["Y"] + ly, e["Z"] + uz


def conveyor(group, name, L, X, Z, rot, frame=None):
    n = props.lname(L)
    P(group, name, frame or "Conveyor_%s_Frame" % n, X, 0, Z, rot)
    P(group, name + "_Belt", "Conveyor_%s_Belt" % n, X, 0, Z, rot, kind="belt", col="box", a=L)



def build_layout():
    LAYOUT.clear()
    for m in SHELL:
        nm = m.name
        if nm == "CraneBridge":
            continue
        P(SHELL_GROUP.get(nm, "Building"), nm.replace("LLASO_WH2_", ""), nm, 0, 0, 0, 0, kind="baked",
          col="none" if nm.endswith(("FloorPaint", "LightBars", "Ducts", "Roof")) else "mesh")

    # ---------------- 1 ORDER: four truck lanes into one collecting belt
    for i, cx in enumerate(shell.BAY_X):
        g, n = "Lanes", "Lane%d" % (i + 1)
        z1 = LINE_Z - 0.53
        conveyor(g, n + "_Conveyor", LEN_B, cx, z1 - LEN_B / 2, N)
        zl = z1 - LEN_B - 1.53 / 2
        P(g, n + "_TruckLoader", "TruckLoader_Body", cx, 0, zl, N)
        P(g, n + "_TruckLoader_Boom", "TruckLoader_Boom", cx, 0, zl - 0.06, N, kind="boom", col="none")
        P(g, n + "_TruckLoader_Belt", "TruckLoader_Belt", cx, 0, zl, N, kind="belt", col="box", a=1.53)
    for s, rot, tag in ((-1, E, "West"), (1, W, "East")):
        for k in range(4):
            conveyor("MainBelt", "Collector%s_%d" % (tag, k + 1), LEN_A, s * (0.53 + LEN_A * (3.5 - k)), LINE_Z, rot,
                     "Conveyor_Merge%s_%d" % (tag, k + 1) if k + 1 in props.MERGE_GAPS else None)
    P("MainBelt", "MergeDeck", "TransferDeck", 0, 0, LINE_Z, N)
    P("MainBelt", "MergeDeck_Guard", "DeckGuard", 0, 0, LINE_Z - 0.53, N)

    # ---------------- 2 INSPECT: one belt through Alpha, then the split
    conveyor("MainBelt", "ToAlpha", LEN_B, 0, LINE_Z + 0.53 + LEN_B / 2, N)
    conveyor("MainBelt", "FromAlpha", LEN_B, 0, SORT_Z - 0.53 - LEN_B / 2, N)
    P("MainBelt", "SorterDeck", "TransferDeck", 0, 0, SORT_Z, N)
    P("MainBelt", "SorterDeck_Guard", "DeckGuard", 0, 0, SORT_Z + 0.53, S)
    P("RobotSpots", "Spot_Alpha", "", 0, 0, ALPHA_Z, E, kind="spot", extra="Alpha")
    P("InspectArea", "InspectionTable", "InspectionTable", 12.1, 0, -21.4, W)
    P("InspectArea", "ProblemItemsShelf", "ProblemItemsShelf", -12.25, 0, -21.3, E)
    P("InspectArea", "ReceivingDesk", "ReceivingDesk", -12.17, 0, -23.75, E)
    P("InspectArea", "WasteBins", "WasteBins", 12.1, 0, -18.7, W)

    # ---------------- 3 STORE: red pickup on the west side of the sorter, blue on the east. Everything past them is open floor for robots
    for grp, nm, sg, rot in (("RedLine", "Red", -1, W), ("ColdLine", "Cold", 1, E)):
        P(grp, "Pickup_" + nm, "PickupStation_" + nm, sg * PICK_X, 0, SORT_Z, rot)
    zd = (shell.COLD_DOOR[0] + shell.COLD_DOOR[1]) / 2
    xd = (shell.COLD_DOOR_S[0] + shell.COLD_DOOR_S[1]) / 2
    P("ColdRoom", "DoorCurtain", "StripCurtain_Door", shell.COLD[0] + 0.1, shell.COLD_DOOR[2] - 0.034, zd, W, kind="curtain", col="none")
    P("ColdRoom", "SouthDoorCurtain", "StripCurtain_Door", xd, shell.COLD_DOOR_S[2] - 0.034, shell.COLD[2] + 0.1, N, kind="curtain", col="none")

    racks = []
    for k, z in enumerate((-16.2, -13.4, -10.6)):
        racks.append(P("RedStore", "RackRed_A%d" % (k + 1), "StorageRack_Red", -11.68, 0, z, E, kind="rack"))
        racks.append(P("RedStore", "RackRed_B%d" % (k + 1), "StorageRack_Red", -6.72, 0, z, W, kind="rack"))
        P("RedStore", "FragileCabinet_%d" % (k + 1), "FragileCabinet", -5.86, 0, z, E, kind="cabinet")
    racks.append(P("ColdStore", "RackCold_B1", "StorageRack_Cold", 6.0, 0, -9.97, S, kind="rack"))
    racks.append(P("ColdStore", "RackCold_B2", "StorageRack_Cold", 8.76, 0, -9.97, S, kind="rack"))
    for k, z in enumerate((-14.95, -13.5, -12.05, -10.6)):
        P("ColdStore", "Freezer_%d" % (k + 1), "FreezerCabinet", 11.82, 0, z, W, kind="cabinet")

    # ---------------- 4 PACK: benches under Golf, belt through Bravo, robot pickup
    x0 = 12.4
    for k in range(3):
        conveyor("PackingLine", "PackingLine_%d" % (k + 1), LEN_A, x0 - LEN_A * (k + 0.5), PACK_Z, W)
    P("PackingLine", "Pickup_Packed", "PickupStation_Packed", x0 - 3 * LEN_A - 0.6, 0, PACK_Z, W)
    P("RobotSpots", "Spot_Bravo", "", BRAVO_X, 0, PACK_Z, W, kind="spot", extra="Bravo;Beta")
    for k, x in enumerate((9.1, 11.1)):
        P("PackingArea", "PackingBench_%d" % (k + 1), "PackingBench", x, 0, PACK_Z - 0.93, S)
    P("PackingArea", "CTBKiosk", "CTBKiosk", 7.6, 0, PACK_Z - 1.1, S)
    P("CraneAndRails", "GolfRailMount", "GolfRailMount", 9.9, 0, shell.HZ - 0.055, S, extra="Golf")
    P("RobotSpots", "Spot_Golf", "", 9.9, 4.35, shell.HZ - 0.055 - 1.46, S, kind="spot", extra="Golf")
    P("CraneAndRails", "CraneBridge", "CraneBridge", 0, 0, -12.6, N, kind="bridge")
    P("RobotSpots", "Spot_Bob", "", 0, shell.BOB_Y, -12.6, N, kind="spot", extra="Bob")

    # CTB supply room: the team's own CTB models on shelves
    shelf = {}
    for k, z in enumerate((-11.7, -8.5, -5.3)):
        shelf[k] = P("CTBSupply", "CTBShelf_%d" % (k + 1), "CTBShelf", 17.9 - 0.38, 0, z, W)
    plan = [(0, 0, ["WASTE-02", "WASTE-02", "WASTE-02", "WASTE-02"]), (0, 1, ["CREW-02", "MED-01", "SCI-01", "EVA-05"]),
            (1, 0, ["CREW-01", "EMER-01", "2U_FLAT", "EVA-04"]), (1, 1, ["FOOD-01", "FOOD-01", "WATER-01", "WATER-01"]),
            (2, 0, ["EVA-02", "EVA-02", "EVA-02", "EVA-02"]), (2, 1, ["COLD-01", "COLD-01", "COLD-01", "COLD-01"])]
    for si, half, ids in plan:
        for lv, cid in enumerate(ids):
            lab, w, h, d = CTB.get(cid) or ("2.0 CTB FLAT",) + FLAT
            lx = -0.72 if half == 0 else 0.72
            x, y, z = at(shelf[si], lx, CTB_SHELF_LEVELS[lv] + h / 2 + 0.004, 0.0)
            if cid == "2U_FLAT":
                P("CTBSupply", "CTB_2U_Flat", "", x, y, z, W, kind="crate", extra="CTB_2U_Flat", text="Rim_CREW")
            else:
                P("CTBSupply", "CTB_%s" % cid, "", x, y, z, W, kind="ctb", extra=cid)
            x, y, z = at(shelf[si], lx, CTB_SHELF_LEVELS[lv] - 0.045, 0.354)
            P("CTBSupply", "Label", "", x, y, z, W, kind="label", col="none", text=lab, a=1.2, b=0.085)
    for cid, X, Z, r in (("GAS-01", 14.2, -12.8, N), ("GAS-03", 15.1, -12.8, N), ("EVA-01", 13.85, -4.2, S), ("EVA-01", 14.5, -4.2, S)):
        P("CTBSupply", "CTB_" + cid, "", X, CTB[cid][2] / 2 + 0.004, Z, r, kind="ctb", extra=cid)

    P("CTBSupply", "CTB_6U", "", 16.35, SIX[1] / 2 + 0.004, -12.75, N, kind="crate", extra="CTB_6U", text="Rim_WATER")
    P("CTBSupply", "CTB_6U_Open", "", 16.35, 0.004, -4.3, N, kind="crate", extra="CTB_6U_Open", text="Rim_EVA", a=LID_OFF)
    for z, r in ((-13.296, N), (-3.704, S)):
        P("CTBSupply", "Label", "", 16.35, 1.35, z, r, kind="label", col="none", text="6.0 CTB", a=1.2, b=0.16)

    # ---------------- out: ready to load
    P("LoadingArea", "BigCTB_LiftTable", "BigCTB_LiftTable", -11.15, 0, -2.05, N)
    P("LoadingArea", "LoadingCradle_1", "LoadingCradle", -8.95, 0, -1.95, N)
    P("LoadingArea", "LoadingCradle_2", "LoadingCradle", -7.25, 0, -1.95, N)
    P("LoadingArea", "SealCabinet", "SealCabinet", -12.54, 0, -5.2, E)

    # ---------------- signs
    dz, hz, wx = shell.DZ + 0.002, shell.HZ - 0.002, shell.XI - 0.002
    sg = lambda *a, **k: P("Signs", *a, col="none", **k)
    sg("Sign_Order", "Sign_Order", 0, 6.75, dz, N)
    for i, cx in enumerate(shell.BAY_X):
        sg("DockNumber_%d" % (i + 1), "DockNumber_%d" % (i + 1), cx, 5.5, dz, N)
    sg("Sign_Inspect", "Sign_Inspect", 0, 6.0, -24.2, N)
    sg("Sign_Inspect_Rods", "Sign_Inspect_Rods", 0, 7.352, -24.2, N)
    sg("Sign_Store", "Sign_Store", -6.22, 3.752, -13.4, E)
    sg("Sign_ColdStore", "Sign_ColdStore", shell.COLD[0] + 0.2, 4.695, zd, W)
    sg("Sign_ColdStore_South", "Sign_ColdStore", xd, 4.695, shell.COLD[2] + 0.2, S)
    sg("Sign_Pack", "Sign_Pack", 9.6, 5.5, hz, S)
    sg("Sign_ReadyToLoad", "Sign_ReadyToLoad", -9.3, 3.4, hz, S)
    sg("Sign_BigCTB", "Sign_BigCTB", -11.15, 2.1, hz, S)
    sg("Sign_CTBSupply", "Sign_CTBSupply", wx, 4.35, -7.2, W)
    sg("Sign_MainFacility", "Sign_MainFacility", 0, 4.82, hz, S)
    sg("Mural_Moon", "Mural_Moon", -wx, 3.1, -4.45, E)
    sg("Sign_Exit", "Sign_Exit", -wx, 2.95, -26.6, E)

    P("Signs", "WarehouseStatusBoard", "WarehouseStatusBoard", 0, 5.95, hz, S, kind="board", col="none")
    P("Signs", "ColdRoomDisplay", "ColdRoomDisplay", 10.6, 3.2, shell.COLD[2] - 0.002, S, col="none")
    for nm, X, Z, r in (("order", 0, -27.9, N), ("inspect", -7.4, -21.6, N), ("red", -9.2, -18.2, N), ("cold", 7.1, -17.6, N), ("pack", 8.4, -7.2, N),
                        ("load", -8.4, -5.4, N), ("robots", 0, -3.1, N), ("arrow", -1.9, -6.2, S), ("arrow", 1.9, -6.2, N)):
        sg("FloorText_" + nm, "FloorText_" + nm, X, 0, Z, r)

    # ---------------- safety
    for X, Z in ((0.86, -24.5), (-0.86, -20.85), (4.55, -4.2)):
        P("Safety", "EStopPost", "EStopPost", X, 0, Z, N)
    for X, Z in ((3.84, -15.35), (3.84, -10.6), (9.48, -16.5), (-4.9, -9.0)):
        P("Safety", "SafetyBollard", "SafetyBollard", X, 0, Z, N)
    for X, Z, r in ((-shell.XI + 0.056, -8.6, E), (shell.XI - 0.056, -23.6, W), (-6.5, shell.DZ + 0.056, N), (-shell.XI + 0.056, -19.8, E)):
        P("Safety", "FireExtinguisher", "FireExtinguisher", X, 0, Z, r)
    P("Safety", "FirstAidBox", "FirstAidBox", -wx, 0, -7.2, E)
    P("Safety", "FirstAidBox", "FirstAidBox", wx, 0, -19.6, W)
    P("Safety", "GuardRail", "GuardRail", -11.86, 0, -17.95, S)
    P("Safety", "GuardRail", "GuardRail", -11.86, 0, -8.85, N)
    for x in (-4.6, 4.6):
        P("Safety", "WarningBeacon", "WarningBeacon", x, 4.6, shell.HZ - 0.2, S, col="none")

    # ---------------- lights
    for x, y in ((-9.3, 8.6), (9.3, 8.6), (0.0, 10.6)):
        for z in (-4.5, -11.5, -18.8, -26.0):
            P("Lights", "WarehouseLight", "", x, y, z, 0, kind="light", col="none", a=3.0, b=15.0, extra="white")
    for z in (-14.6, -11.2):
        P("Lights", "ColdRoomLight", "", 7.6, 4.3, z, 0, kind="light", col="none", a=2.2, b=8.0, extra="cold")
    P("Lights", "CTBSupplyLight", "", 15.4, 3.95, -8.5, 0, kind="light", col="none", a=2.4, b=8.0, extra="white")

    # easter eggs: Luma hugs her star on the seal cabinet in the green zone, Pippa drinks cocoa on a freezer
    P("LoadingArea", "MiniPlush_Luma", "MiniPlush_Luma", -12.28, 1.901, -5.5, face_to(1.0, 0.25), kind="prop", col="none")
    P("ColdStore", "MiniPlush_Pippa", "MiniPlush_Pippa", 11.66, 2.101, -11.75, face_to(-1.0, -0.25), kind="prop", col="none")

    T = BELT_TOP + 0.001
    # ---------------- robot hand-over points and belt paths (empty objects for the team's scripts)
    for nm, X, Y, Z, r in (("Point_Pickup_Red", -PICK_X, T, SORT_Z, W), ("Point_Pickup_Cold", PICK_X, T, SORT_Z, E),
                           ("Point_Pickup_Packed", x0 - 3 * LEN_A - 0.6, T, PACK_Z, W), ("Point_PackingBench_1", 9.1, 0.921, PACK_Z - 0.93, S),
                           ("Point_PackingBench_2", 11.1, 0.921, PACK_Z - 0.93, S), ("Point_BigCTB", -11.15, 0.5, -2.05, N),
                           ("Point_Load_1", -8.95, 0.18, -1.95, N), ("Point_Load_2", -7.25, 0.18, -1.95, N), ("Point_RobotTurn", 0, 0, -12.6, N),
                           ("Point_ToFacility", 0, 0, -1.4, N), ("Point_ColdRoomDoor", 3.4, 0, zd, E), ("Point_ColdRoomSouthDoor", xd, 0, -17.2, N), ("Point_CTBSupply", 14.6, 0, -7.2, E)):
        P("RobotSpots", nm, "", X, Y, Z, r, kind="point", col="none")
    trunk = [(0, T, LINE_Z), (0, T, ALPHA_Z), (0, T, SORT_Z)]
    for i, cx in enumerate(shell.BAY_X):
        path("Path_Dock%d_To_Sorter" % (i + 1), [(cx, T, -29.0), (cx, T, LINE_Z)] + trunk)
    path("Path_Sorter_To_Red", [(0, T, SORT_Z), (-PICK_X, T, SORT_Z)])
    path("Path_Sorter_To_Cold", [(0, T, SORT_Z), (PICK_X, T, SORT_Z)])
    path("Path_Packing_To_Pickup", [(12.0, T, PACK_Z), (BRAVO_X, T, PACK_Z), (x0 - 3 * LEN_A - 0.6, T, PACK_Z)])
    return LAYOUT


def path(name, pts):
    P("BeltPaths", name, "", 0, 0, 0, 0, kind="path", col="none", text=";".join("%.3f,%.3f,%.3f" % (-x, y, z) for x, y, z in pts))


def face_to(dx, dz):
    return math.degrees(math.atan2(-dx, dz)) % 360


# ------------------------------------------------------------------ geometry used by the checks and the renders

def tris_of(m):
    out = []
    for mat, items in m.groups.items():
        for kind, pts, uvs, n in items:
            for t in (((0, 1, 2),) if kind == "tri" else ((0, 1, 2), (0, 2, 3))):
                out.append([pts[k] for k in t])
    return np.array(out, float).reshape(-1, 3, 3)


def place(T, e):
    """Unity-local triangles -> file coordinates (x mirrored, so winding is reversed too)."""
    th = math.radians(e["rot"])
    x, z = T[..., 0], T[..., 2]
    R = np.stack([e["X"] - (x * math.cos(th) + z * math.sin(th)), e["Y"] + T[..., 1], e["Z"] - x * math.sin(th) + z * math.cos(th)], -1)
    return R[:, ::-1]


def ctb_model(cid):
    lab, w, h, d = CTB[cid]
    m = Model("ctb_" + cid)
    col = "m_ctb_" + cid.split("-")[0]
    core.MATERIALS.setdefault(col, None)
    if cid.startswith("GAS"):
        m.cylinder(0, 0, w / 2, -h / 2, h / 2, "m_steel_dark", n=14)
        m.cylinder(0, 0, w / 2 + 0.004, -0.1, 0.1, col, n=14)
        return m
    m.box(-w / 2, -h / 2, -d / 2, w / 2, h / 2, d / 2, "m_steel_dark")
    for s in (-1, 1):
        a, b = sorted((s * w / 2, s * (w / 2 - 0.03)))
        m.box(a - 0.003, -h / 2 - 0.003, -d / 2 - 0.003, b + 0.003, h / 2 + 0.003, d / 2 + 0.003, col)
    return m


def crate_model(name, col):
    """The generated CTB_*.obj files as a model, for the checks and the plan."""
    m = Model(name + col)
    core.MATERIALS.setdefault("m_ctb_" + col, None)
    parts = [(name + "_Body", 0, 0), (name + "_Rim", 0, 0)] if name != "CTB_6U_Open" else [
        ("CTB_6U_Open_Crate_Body", 0, 0), ("CTB_6U_Open_Crate_Rim", 0, 0), ("CTB_6U_Open_Lid_Body", LID_OFF, 0.002), ("CTB_6U_Open_Lid_Rim", LID_OFF, 0.002)]
    for f, dx, dy in parts:
        V = []
        for ln in open(os.path.join(MODEL_DIR, f + ".obj")):
            t = ln.split()
            if t[:1] == ["v"]:
                V.append((-float(t[1]) + dx, float(t[2]) + dy, float(t[3])))
            elif t[:1] == ["f"]:
                p = [V[int(k.split("/")[0]) - 1] for k in reversed(t[1:])]
                n = np.cross(np.subtract(p[1], p[0]), np.subtract(p[2], p[0]))
                m.tri("m_steel_dark" if f.endswith("Body") else "m_ctb_" + col, p, tuple(n / (np.linalg.norm(n) or 1)))
    return m


def model_for(e, models):
    if e["kind"] == "crate":
        k = e["extra"] + e["text"]
        if k not in models:
            models[k] = crate_model(e["extra"], e["text"][4:])
        return models[k]
    if e["model"]:
        return models[e["model"]]
    if e["kind"] == "ctb":
        k = "ctb_" + e["extra"]
        if k not in models:
            models[k] = ctb_model(e["extra"])
        return models[k]
    return None


# ------------------------------------------------------------------ checks

GAP, EPS, INSIDE = 0.0030, 0.0008, 0.001


def seg_hits(A, B, nB, dB):
    """Any edge of triangle set A passing through the paired triangle of set B (same length arrays)."""
    hit = np.zeros(len(A), bool)
    a, b, c = B[:, 0], B[:, 1], B[:, 2]
    for u, v in ((0, 1), (1, 2), (2, 0)):
        p, q = A[:, u], A[:, v]
        sp, sq = (p * nB).sum(1) - dB, (q * nB).sum(1) - dB
        cross = ((sp < -EPS) & (sq > EPS)) | ((sp > EPS) & (sq < -EPS))
        t = np.where(cross, sp / np.where(sp == sq, 1, sp - sq), 0)
        x = p + (q - p) * t[:, None]
        ok = cross
        for P0, P1 in ((a, b), (b, c), (c, a)):
            e = P1 - P0
            s = (np.cross(e, x - P0) * nB).sum(1) / np.maximum(np.linalg.norm(e, axis=1), 1e-12)
            ok = ok & (s > INSIDE)
        hit |= ok
    return hit


def flat_overlap(A, B, n):
    k = np.argmax(np.abs(n), axis=1)
    keep = np.array([[1, 2], [0, 2], [0, 1]])[k]
    i = np.arange(len(A))[:, None, None]
    a = A[i, np.arange(3)[None, :, None], keep[:, None, :]]
    b = B[i, np.arange(3)[None, :, None], keep[:, None, :]]
    ok = np.ones(len(A), bool)
    for poly in (a, b):
        for j in range(3):
            e = poly[:, (j + 1) % 3] - poly[:, j]
            ax = np.stack([-e[:, 1], e[:, 0]], -1) / np.maximum(np.linalg.norm(e, axis=1), 1e-12)[:, None]
            pa, pb = (a * ax[:, None]).sum(2), (b * ax[:, None]).sum(2)
            ok &= (pa.max(1) > pb.min(1) + 1e-3) & (pb.max(1) > pa.min(1) + 1e-3)
    return ok


def clash_check(objs, allowed):
    """objs: [(name, tris in file coords)]. Finds flicker (same-facing faces < 3 mm apart) and parts poking through each other."""
    data = []
    for nm, T in objs:
        n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        ln = np.linalg.norm(n, axis=1)
        k = ln > 1e-9
        T, n = T[k], n[k] / ln[k][:, None]
        data.append((nm, T, n, (n * T[:, 0]).sum(1), T.min(1), T.max(1), T.min((0, 1)), T.max((0, 1))))
    res = {}
    for i in range(len(data)):
        A = data[i]
        for j in range(i, len(data)):
            B = data[j]
            if (A[6] > B[7] + GAP).any() or (B[6] > A[7] + GAP).any():
                continue
            if allowed(A[0], B[0]):
                continue
            ia = np.where(((A[4] <= B[7] + GAP) & (A[5] >= B[6] - GAP)).all(1))[0]
            ib = np.where(((B[4] <= A[7] + GAP) & (B[5] >= A[6] - GAP)).all(1))[0]
            for c in range(0, len(ia), 400):
                ic = ia[c:c + 400]
                near = ((A[4][ic][:, None] <= B[5][ib][None] + GAP) & (A[5][ic][:, None] >= B[4][ib][None] - GAP)).all(2)
                p, q = np.where(near)
                p, q = ic[p], ib[q]
                if i == j:
                    k = p < q
                    p, q = p[k], q[k]
                if not len(p):
                    continue
                dot = (A[2][p] * B[2][q]).sum(1)
                cop = (dot > 0.9999) & (np.abs(A[3][p] - B[3][q]) < GAP)
                if cop.any():
                    pp, qq = p[cop], q[cop]
                    o = flat_overlap(A[1][pp], B[1][qq], A[2][pp])
                    if o.any():
                        res.setdefault(("flicker", A[0], B[0]), A[1][pp[o][0]].mean(0))
                if i != j:
                    k = np.abs(dot) < 0.9999
                    pp, qq = p[k], q[k]
                    if len(pp):
                        h = seg_hits(A[1][pp], B[1][qq], B[2][qq], B[3][qq]) | seg_hits(B[1][qq], A[1][pp], A[2][pp], A[3][pp])
                        if h.any():
                            res.setdefault(("clips", A[0], B[0]), A[1][pp[h][0]].mean(0))
    return res


def neighbours():
    f = os.path.join(core.HERE, "src", "neighbours.json")
    return [(k, np.array(v, float)) for k, v in json.load(open(f)).items()] if os.path.exists(f) else []


# parts that touch or pass through each other on purpose
OK_PAIRS = [("Walls", "HallDoorFrame"), ("Sign_CTBSupply", "Roof"), ("Roof", "Exterior"), ("DoorCurtain", "ColdRoom"), ("Boom", "TruckLoader"), ("Walls", "Roof"), ("Walls", "Windows"), ("Walls", "Docks"), ("Walls", "Floor"),
            ("Walls", "Annex"), ("Walls", "CTBSupplyRoom"), ("Walls", "Exterior"), ("LightBars", "Roof"), ("Ducts", "Roof"), ("CraneRunway", "Roof"),
            ("Floor", "Docks"), ("Floor", "Exterior"), ("Floor", "ColdRoom"), ("Floor", "CTBSupplyRoom"), ("Docks", "Exterior"), ("Roof", "Windows")]


def allowed(a, b):
    if a == b and a.startswith("CTB_"):                            # stand-ins for the team's own CTB prefabs
        return True
    if a == b:
        return a in ("Roof", "Walls", "Windows", "Docks", "Exterior", "Ducts", "LightBars", "CTBSupplyRoom", "CraneRunway")  # welded structure
    if "FloorPaint" in (a, b) and "FloorText" not in a + b:      # things may stand on a painted line
        return True
    if a.startswith("ext:") and b.startswith("ext:"):
        return True
    for x, y in OK_PAIRS:
        if (a.endswith(x) and b.endswith(y)) or (a.endswith(y) and b.endswith(x)):
            return True
    return False


def footprint(T):
    return T[..., 0].min(), T[..., 2].min(), T[..., 0].max(), T[..., 2].max()


# robot sizes in GameTest (width, length, height). Foxtrot at scale 1.65, the largest that fits under the hall door
ROBOTS = {"Foxtrot": (2.52, 5.69, 3.58), "Hotel": (1.47, 2.06, 2.82), "Echo": (1.82, 2.50, 1.06), "Charlie": (1.52, 2.34, 1.91), "Delta": (1.57, 1.62, 0.58)}
# lanes that have to stay open: (what, x0, x1, z0, z1, clear width needed, height that must be free)
LANES = [("robot crossing", -3.7, 3.7, -16.0, -0.7, 3.6), ("red store aisle", -11.0, -7.4, -18.9, -3.0, 3.6), ("lane to the CTB supply room", 3.9, 12.6, -8.84, -5.56, 3.6),
         ("cold room west door", 3.6, 6.4, -14.8, -11.2, 3.6), ("cold room south door", 5.3, 8.9, -18.6, -14.0, 3.6), ("cold room floor", 4.6, 11.2, -15.9, -10.7, 3.6),
         ("inspection floor west", -11.8, -3.2, -25.1, -18.2, 3.6), ("inspection floor east", 3.2, 11.6, -25.1, -16.7, 3.6),
         ("west walkway to the docks", -12.25, -10.35, -29.5, -24.6, 2.2), ("east walkway to the docks", 10.35, 12.25, -29.5, -24.0, 2.2),
         ("side exit door", -12.5, -11.0, -27.4, -25.8, 2.4), ("way out to the facility", -5.6, 3.8, -2.9, -0.3, 3.6)]


def lane_check(objs):
    out = []
    for what, x0, x1, z0, z1, h in LANES:
        for nm, T in objs:
            if nm in ("Floor", "FloorPaint") or nm.startswith(("FloorText", "ext:")) or nm.endswith("Curtain"):
                continue
            lo, hi = T.min(1), T.max(1)
            k = (hi[:, 0] > x0) & (lo[:, 0] < x1) & (hi[:, 2] > z0) & (lo[:, 2] < z1) & (hi[:, 1] > 0.06) & (lo[:, 1] < h)
            if k.any():
                out.append("%s is in the %s" % (nm, what))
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
    out = ["// Generated by tools/build_warehouse.py. Edit the Python script and run it again.",
           "// Positions are in LLASO_Warehouse's Unity-local frame (OBJ x negated, metres). rotY = Unity yaw of the prop's front (+Z).",
           "using UnityEngine;", "", "namespace LLASO.Warehouse", "{", "    public static class WarehouseLayout", "    {",
           "        public struct Placement", "        {", "            public string group, name, model, kind, col, text, extra;",
           "            public Vector3 position;", "            public float rotY, a, b;", "        }", "",
           "        public static readonly string[] Groups = { " + ", ".join(q(g) for g in GROUPS) + " };", "",
           "        // storage slots inside one rack bay (local to the rack): shelf tops and slot centres",
           "        public static readonly float[] RackLevels = { " + ", ".join("%.3ff" % (v - 0.009) for v in RACK_LEVELS) + " };",
           "        public static readonly float[] RackSlots = { -0.85f, 0f, 0.85f };", "",
           "        public static readonly Placement[] Placements = new Placement[]", "        {"]
    for e in L:
        out.append("            new Placement { group = %s, name = %s, model = %s, kind = %s, col = %s, text = %s, extra = %s, "
                   "position = new Vector3(%.4ff, %.4ff, %.4ff), rotY = %.1ff, a = %.4ff, b = %.3ff }," % (
                       q(e["group"]), q(e["name"]), q(e["model"]), q(e["kind"]), q(e["col"]), q(e["text"]), q(e["extra"]),
                       -e["X"] + 0.0, e["Y"], e["Z"], e["rot"], e["a"], e["b"]))
    out += ["        };", "    }", "}", ""]
    with open(os.path.join(SCRIPT_DIR, "WarehouseLayout.cs"), "w") as fh:
        fh.write("\n".join(out))


SHELL = []


def generate():
    for d in (TEX_DIR, MODEL_DIR, SCRIPT_DIR):
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            if d != SCRIPT_DIR and f.endswith((".png", ".obj", ".mtl")) and not f.startswith("CTB_"):
                os.remove(os.path.join(d, f))
    textures.make_textures()
    SHELL[:] = shell.build_shell()
    models = {m.name: m for m in SHELL + props.build_props()}
    L = build_layout()
    used = {e["model"] for e in L if e["model"]}
    used |= {k for k in models if k.startswith(("Supply_", "Bin_"))}         # kept in the pack for later, not placed
    for nm in sorted(used):
        models[nm].write(os.path.join(MODEL_DIR, nm + ".obj"))
    tex = {MATERIALS[g] for nm in used for g in models[nm].groups}
    for f in os.listdir(TEX_DIR):
        if f[:-4] not in tex:
            os.remove(os.path.join(TEX_DIR, f))
    for k in [k for k, v in MATERIALS.items() if v not in tex]:
        del MATERIALS[k]
    write_mtl()
    write_cs(L)
    return models, L


def placed(models, L):
    cache, out = {}, []
    for e in L:
        m = model_for(e, models)
        if m is None:
            continue
        if m.name not in cache:
            cache[m.name] = tris_of(m)
        out.append((e["name"], place(cache[m.name], e)))
    return out


def main():
    models, L = generate()
    objs = placed(models, L)
    print("%d models, %d placements, %d materials, %d triangles" % (
        len({e["model"] for e in L if e["model"]}), len(L), len(MATERIALS), sum(len(t) for _, t in objs)))
    probs = ["%s: %s / %s near %s" % (k[0], k[1], k[2], np.round(v, 2).tolist()) for k, v in sorted(clash_check(objs + neighbours(), allowed).items())]
    probs += lane_check(objs)
    import route_check
    probs += route_check.run(objs, L)
    for p in probs:
        print("CHECK", p)
    print("checks passed" if not probs else "%d problems" % len(probs))
    import preview
    preview.draw(models, L, objs)


if __name__ == "__main__":
    sys.dont_write_bytecode = True
    main()
