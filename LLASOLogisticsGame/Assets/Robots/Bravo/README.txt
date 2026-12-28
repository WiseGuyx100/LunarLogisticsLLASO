PIXEL PACKERS - INSPECTION UNIT "BRAVO"
Stationary CTB inspection + seal verification gantry (secondary robot, conveyor convergence)

QUICK INTEGRATION (3 steps)
1. Drag the whole "BravoRobot" folder into your Unity project's Assets folder.
2. Menu bar:  Pixel Packers > Setup Inspection Robot BRAVO
   (builds the materials, hooks up textures/emission, adds colliders, saves Inspection_Robot_Bravo.prefab)
3. Drag Inspection_Robot_Bravo.prefab into your scene over the belt.
   Works in URP or Built-in. If you skip step 2, the OBJ still imports with textured MTL materials.

SCALE / ORIENTATION
- 1 unit = 1 metre. Y-up. Pivot = floor, centred between the towers. Front = +Z (sign + screens face +Z and -Z).
- The belt should run along the Z axis, straight through the arch.
- Overall: 2.80 W x 1.14 D x 2.25 H (2.64 H with the stack light).
- Opening: 1.70 W x 1.40 H at the sides / 1.55 H at centre. A hex CTB (about 0.90 x 0.82 x 0.43 m) clears it
  with room to spare when the belt top is roughly 0.5 m or lower. Belt height is up to you: raise/lower the robot.
- Note: this was built and previewed outside Unity, so check scale against your own CTB model on import.

SIDES (as requested)
- -X side : Pixel Packers LOGO panel
- +X side : "INSPECTION PROCESS" info panel (Check Seal / Verify Contents / Inspect for Damage / Confirm Label)
- Front & back: header sign, "Seal Integrity..." checklist screen (left), "CTB APPROVED" screen (right)

CHILD OBJECTS (named so you can script them later; no code needed now)
 Frame, Base, Accents, Vents, Sign, Screens, Panel_Logo, Panel_Info, SideLights
 Cam_Top_LF / LB / RF / RB      4 overhead cameras (seal + latch check)
 Cam_Side_L1-3, Cam_Side_R1-3   6 side cameras (label + damage check)
 Projector_L / R + ScanBeam_L / R   translucent scan cones: enable/disable the ScanBeam objects
 StackLight_Red / Amber / Green (+ StackLight_Base): enable/disable or change emission to show status

BRAND COLOURS USED (from your brand kit)
 Purple #8d3adb | Blue #1b51df | Cyan #2db9dc | Green #0ad600 | Black #000000
 The body is a light panelled metal so the brand colours pop (same idea as your concept art).

TEXTURES (PNG, in Textures/)
 BRV_Body_Albedo + BRV_Body_Normal (tiling), BRV_Logo, BRV_InfoPanel, BRV_Sign, BRV_ScreenChecklist, BRV_ScreenApproved
 The screen textures are also used as the emission map, so they glow without needing extra lights.

STATS: about 4,300 triangles, 15 materials, 27 child objects.
