PIXEL PACKERS - INSTALLER ROBOT (robot 1 of 9)
=================================================
SETUP (30 seconds)
1. Drag the whole "PixelPackers_InstallerRobot" folder into your Unity project's Assets folder.
2. Wait for import. The prefab builds itself automatically.
   (If it doesn't: menu  Pixel Packers > Build Installer Robot Prefab)
3. Drag  PP_InstallerRobot.prefab  into your scene. Done.

Works with Built-in and URP (auto-detected). HDRP is not set up.

WHAT YOU GET
- 1 prefab with a jointed hierarchy ready for code later:
  Body > Turret > Arm_L/R_Upper > Fore > Gripper,  Body > Pod_FL/FR/RL/RR (tracked legs)
- Size ~0.9 m wide x 1.1 m long x 1.65 m tall (refrigerator-ish). Scale the root to resize.
- Front = +Z. Camera lens on the front, access/status panel on the BACK, logo plaque on BOTH sides.
- Brand colors: purple 8d3adb, blue 1b51df, cyan 2db9dc, green 0ad600, black.
- Cyan/green/screen parts glow (emission). Add Bloom in your post-processing for the best look.
- PP_Logo_Transparent.png in Textures = your logo with a clear background (reuse anywhere).
- Models/PP_InstallerRobot_Assembled.obj = whole robot as one static mesh (fallback;
  then use Pixel Packers > Apply Robot Materials To Selection).

NOTES
- Pivots: Turret spins on Y, arm joints bend on X, pods swing on X at the hip (for later scripts).
- Textures: Hull 2048, others 512-1024. Delete _Emission maps if you don't want glow.
