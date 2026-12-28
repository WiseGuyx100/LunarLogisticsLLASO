PIXEL PACKERS - INSPECTOR BOT  (support / scan robot asset)

IMPORT
1. Copy this folder to  Assets/PixelPackers/InspectorBot/  (keep that exact path).
2. Menu:  Pixel Packers > Setup Inspector Bot Materials  (builds materials, remaps them onto the model).
3. Drag Models/PP_InspectorBot.obj into the scene.  Scale 1 = 1 meter (~1m long, ~1.2m tall with arm up).
   If it faces backward, rotate 180 on Y.  Tip: OBJ import flips X, which is harmless (model is symmetric).

PARTS (child objects): Chassis, SensorNose, Lidar, LinkAntenna, Trim, Wheels, Arm, SensorHead, LinkProbe, HeadTrim
MATERIALS: PP_Body, PP_Metal, PP_Rubber, PP_Trim (brand purple #8d3adb), PP_Glass,
           PP_Glow (left half blue #1b51df-ish / right half green #0ad600, emissive), PP_Decal (pixel-packer plate)
TEXTURES (1024px): BaseMap, Normal, MetallicSmoothness (R=metallic, A=smoothness), Emission

NOTES
- Bluetooth/"link" hardware: the LinkProbe on the head and the green-tipped LinkAntenna on the rear are
  separate objects so you can add pulse/scan effects (blink the Glow material emission, add a light/cone).
- Everything is one OBJ so pivots sit at the origin. For a working arm, rig it in Blender (or I can export
  segments with proper pivots as separate files).
