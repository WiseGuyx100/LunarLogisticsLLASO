PIXEL PACKERS - RAIL-GUIDED CEILING ROBOT ARM (Robot 1 of 9)
============================================================
Files
  PixelPackers_RailArm.fbx   <- use this in Unity (jointed hierarchy, 1 material)
  PixelPackers_RailArm.glb   <- backup (Blender / glTFast). Same hierarchy.
  PixelPackers_RailArm.obj   <- backup (Blender). Static, no hierarchy.
  Textures/                  <- Albedo, Emission, MetallicSmoothness, plus the transparent logo

IMPORT (about 2 minutes)
 1. Drag the whole PixelPackers_RailArm folder into Assets/.
 2. Click the FBX > Inspector > Model tab: Scale Factor 1, Convert Units ON. Apply.
 3. Rig tab: Animation Type = None. (Generic if you animate it later.) Apply.
 4. Materials tab: Location = Use External Materials (Legacy) > Extract Materials... (or just create
    a new Material and assign it to the model).
 5. In that material:
      Albedo            -> PP_RailArm_Albedo
      Emission (tick)   -> PP_RailArm_Emission, set emission color to white
      Metallic map      -> PP_RailArm_MetallicSmoothness (smoothness source = Metallic Alpha)
    Built-in Standard and URP/Lit both use these slots.
 6. Select ALL THREE textures > Filter Mode = Point (no filter), Compression = None.
    That keeps the pixel-art look and stops colours bleeding between palette swatches.
 7. Drag the FBX into the scene. Origin (0,0,0) is the ceiling mounting point, the model hangs
    down toward -Y. Place it at ceiling height (e.g. y = 2.44 in the 8 ft / 2.44 m container).

SIZE (meters, 1 unit = 1 m)
  Rail 2.20 long x 0.30 wide (duplicate/stretch the "Rail" child for longer containers)
  Carriage 0.44 x 0.30, hangs 1.45 m below ceiling in default pose, reaches 0.49 m toward +Z
  Gripper opening 0.51 m (fits the largest CTB edge, 0.502 m)
  ~2,100 triangles, one material, one 512x256 texture.

PARTS = READY-MADE JOINTS (every pivot sits on the real joint, rotations are all zero)
  Rail                              static track
  Carriage          slide X         travels along the rail  (move localPosition.x)
   ColumnOuter                      fixed sleeve
    ColumnInner    slide Y          telescopes down/up       (localPosition.y, roughly 0 to +0.17)
     Turntable     rotate Y         swings the arm to either rack wall
      Shoulder                      fixed yoke
       UpperArm    rotate X         shoulder pitch
        Forearm    rotate X         elbow
         Wrist     rotate X         keeps the hand level
          Gripper
           FingerL / FingerR  slide X   close = move each finger toward center (~0.04 m each for a 0.425 m box)

DESIGN NOTES
  - Logo is on both long sides of the carriage (flat, no text, so it never reads mirrored).
  - The "eyes" face +X, the direction the carriage travels.
  - Colours are your brand kit: #8d3adb purple, #1b51df blue, cyan, #0ad600 green, black.
  - The FBX was written by hand-made script and could not be test-opened in Unity here.
    If it misbehaves, import the .glb with the glTFast package instead.
