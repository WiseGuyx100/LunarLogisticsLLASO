PIXEL PACKERS - TRANSPORT BOT (robot 1 of 9)
============================================
Model + textures only (no code). Units = meters, front = +Z, up = +Y, pivot = floor center.
Footprint 0.90 x 1.20 m, height ~0.53 m (low enough to slide under racks). Scale uniformly to resize.

INSTALL (2 steps)
1. Drag the whole PixelPackers_TransportBot folder into your Unity project's Assets folder.
2. Menu bar: Pixel Packers > Build Transport Bot Prefab
   -> creates Materials/ and Prefabs/PP_TransportBot.prefab (Built-in and URP both work).
Then drag Prefabs/PP_TransportBot.prefab into your scene.

PREFAB HIERARCHY
 PP_TransportBot (BoxCollider)
  Body_Skirt, Body_Shell, Body_UnderGlow, Logo_Frame/Face (both flanks), Screen_Frame/Face (back), Light_Head, Light_Tail
  Wheel_FL / Wheel_FR / Wheel_RL / Wheel_RR   (pivot on axle - rotate on X to spin)
  LiftPlatform                                 (move on Y to lift a rack)
  FrontCamera                                  (mount point; parent a Unity Camera here if wanted)

TWEAKS
- Shell color: change the Base Color tint on PP_Shell.mat (texture is near-white).
- Glow brightness: Emission color on PP_Glow.mat.
- Logo: replace Textures/PP_Logo.png (same aspect, ~1.68:1). Screen: Textures/PP_Screen.png.
Palette used: #8d3adb  #1b51df  #2db9dc  #0ad600  #000000
