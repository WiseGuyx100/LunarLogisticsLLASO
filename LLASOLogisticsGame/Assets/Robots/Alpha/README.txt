PIXEL PACKERS - INSPECTION ROBOT (stationary scan / ID unit)
============================================================
Model + textures only (no code). ~9,000 triangles, 7 child objects, 4 materials.

QUICK START (2 steps)
1. Drag the whole "PixelPackers_InspectionRobot" folder into your Unity project's Assets folder.
2. Menu bar: Pixel Packers > Setup Inspection Robot (Materials + Prefab)
   -> creates the materials and "PP_InspectionRobot.prefab". Drag the prefab into your scene.
   (Works for Built-in and URP. I could not open Unity here, so this script is untested in
   the editor - if anything looks off, use the manual table below.)

MANUAL MATERIALS (Standard or URP/Lit) - only if you skip the script
  PP_Atlas         Albedo: PP_Atlas_Albedo      Metallic map (smoothness in alpha): PP_Atlas_MetallicSmoothness
                   (turn sRGB OFF on that one)   Emission: PP_Atlas_Emission, intensity ~1.5
  PP_Screen        Albedo + Emission: PP_Screen (intensity ~1.2)
  PP_LogoPlate     Albedo + Emission: PP_LogoPlate (intensity ~0.6)
  PP_ControlPanel  Albedo + Emission: PP_ControlPanel (intensity ~0.9)

SCALE / ORIENTATION  (1 unit = 1 meter, pivot = center of the floor footprint)
  Belt direction ........ X axis (belts enter/exit at the +X and -X faces)
  Tunnel opening ........ 1.10 m wide (Z) x 0.90 m tall (Y)
  Belt top surface ...... Y = 0.78 m  (the built-in "PP_ScanBed" is a short belt-colored bed at that height)
  Belt ends ............. stop at X = +/-0.60 m (face of the bezel), so your belts butt right up to it
  Overall size .......... 1.2 m (X) x 1.8 m (Z) x ~2.7 m tall incl. monitor
  Control panel ......... +Z side      Logo plate ... -Z side      Monitor faces +Z (tilted slightly down)
  Rotate the prefab 180 deg on Y if you want those sides swapped. Scale the root uniformly to resize
  (CTB 6.0 = 0.90 x 0.82 x 0.53 m fits through the tunnel).

CHILD OBJECTS (handy for later coding)
  PP_InspectionRobot_Body  housing, bezels, monitor casing, side details
  PP_Glow                  purple tunnel trims, green status bars, top LEDs, monitor lights
  PP_ScanBed               short belt/rails inside the tunnel (delete it if your belt runs through)
  PP_ScanRing              cyan scan ring in the middle of the tunnel (enable/disable or animate for a scan effect)
  PP_Screen / PP_LogoPlate / PP_ControlPanel   flat textured quads - swap the texture to change what they show

COLLIDERS: none included. Add a BoxCollider to the Body for the outside; for boxes passing through,
use two or three BoxColliders (left wall, right wall, roof) instead of a MeshCollider.

COLORS (from the brand kit)  purple #8d3adb | blue #1b51df | cyan #2db9dc | green #0ad600 | black #000000
Textures/PP_Logo_Transparent.png is the logo with a transparent background for UI use.
