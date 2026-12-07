PIXEL PACKERS - ROOF RAIL PACKING / INSTALL ROBOT  (Robot 1 of 9)
=================================================================

EASIEST INTEGRATION (2 steps)
  1. Unzip. Copy the "PixelPackers" folder (inside Unity_Assets) into your Unity project's Assets folder.
  2. Let Unity import and compile (Editor script included). The prefab is built automatically:
       Assets/PixelPackers/Robots/RoofRail/Prefabs/PP_RoofRailRobot.prefab
     (If it doesn't appear: menu  Pixel Packers > Robots > Build Roof Rail Robot Prefab)
  Drag the prefab into your scene. Done. Works in URP, HDRP (best effort) and Built-in.

PLACEMENT
  - Units: meters (1 unit = 1 m). Pivot/origin = the CEILING MOUNTING PLANE, centered on the rail.
    Put the prefab at your roof height (e.g. Y = 10.5) and the robot hangs down from it.
  - Total size: 18.8 m (rail, X) x 10.5 m (tall, Y) x ~9.5 m (Z, arm reach is +Z).
  - Scale the root uniformly if it's too big for your facility (about 0.3-0.5 for a 40 ft container hall).
  - 35.6k triangles, 10 materials, 64 mesh objects.

HIERARCHY (already set up for rigging later; rest pose, axes = world axes)
  PP_RoofRailRobot
   |- Rail                (static: I-beam rails, hangers, cable tray)
   '- Carriage            (slides along X on the rail)
       '- Turret          (rotate about Y)
           '- Mast       (telescopes: move along Y)
               '- Shoulder   (pitch: rotate about X)
                   '- Elbow      (pitch: rotate about X)
                       '- Wrist      (pitch: rotate about X)
                           '- HandRoll    (roll: rotate about Y)
                               |- FingerL  (slide in X)
                               '- FingerR  (slide in X)
  Each joint's pivot sits at its real hinge point, and hydraulic cylinders are split between the two links they connect.

BRAND
  Palette from the brand kit: #8d3adb purple, #1b51df blue, #2db9dc cyan, #0ad600 green, #000000 black.
  The logo and "PIXEL PACKERS" wordmark are cut straight from the brand kit slides and live in the decal atlas
  (Textures/PP_Decal_*). Logo: both turret sides + both sides of the upper arm. Wordmark: turret front + forearm.
  LED strips use a segmented purple>blue>cyan>green pixel gradient (echoes the logo's pixel tail).

TEXTURES (per material set: BaseColor, Normal, MetalSmooth [R=metal, A=smoothness], Emission where used)
  PP_Armor, PP_Plate (also tinted purple/blue), PP_Metal (also tinted as rails), PP_Rubber, PP_Glow, PP_Lens, PP_Decal.

OTHER FORMATS
  Other_Formats/PP_RoofRailRobot.glb   Full hierarchy + PBR materials (Blender, or Unity with glTFast).
  Unity_Assets/                        Same files as the .unitypackage, loose.

TO CHANGE THE LOGO OR COLORS
  Edit Textures/PP_Decal_BaseColor.png (+ _Emission for glowing parts). Same layout, no re-export needed.
  Material tints are on the .mat files.

Source/ holds the generator scripts (Python) so the other 8 robots can reuse the same textures, materials and parts.
