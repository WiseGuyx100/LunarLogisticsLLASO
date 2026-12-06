PIXEL PACKERS - TRANSPORT BOT (NO-FACE VARIANT: plain dark sensor screen + camera) (hangar <-> warehouse hauler)

IMPORT (30 seconds)
1. Drag the whole PixelPackers_TransportBotNoFace folder into your Unity Assets window.
2. Menu bar: Pixel Packers > Build Transport Bot Prefab
3. Drag the new TransportBotNoFace.prefab (in the same folder) into your scene. Done.

WHAT YOU GET
- One mesh set, ONE material, ONE texture (+ emission map). ~7.5k triangles, so 20+ copies are cheap.
- Units are metres. Pivot is on the ground, centre of the robot. Front of the robot = +Z.
- Footprint 1.04 m x 1.04 m, height 0.385 m. The flatbed is 0.91 m square (fits up to a 6.0 CTB, 0.897 x 0.818 m).
- CargoAnchor (child of the prefab) sits at the middle of the flatbed surface: parent or place boxes there.
- Parts are separate objects so they can be animated later:
    CargoPlate (the flatbed - can move up/down for a lift animation)
    Camera (front lens), Wheel_FL / Wheel_FR / Wheel_BL / Wheel_BR (each gets a centred pivot; spin around local X)
- Glowing bits (eyes, light strips, rear LED) use the emission map. Turn the emission colour down/up on TransportBotNoFace_Mat.

TEXTURE MAP (TransportBotNoFace_Albedo.png, 1024x1024)
  top-left: face screen | middle rows: flat colour swatches (brand palette) | bottom-left: logo | bottom-right: flatbed pattern
  To recolour a robot variant, copy the material + texture and repaint the swatch cells.

FILES
  TransportBotNoFace.obj/.mtl  - main model for Unity     TransportBotNoFace.glb - same model for Blender / glTFast
  PixelPackers_Logo_Source.png - the logo cut out from your brand kit

NOTES
- Works with URP and the Built-in pipeline (auto-detected). For HDRP, assign the textures to an HDRP/Lit material by hand.
- If your albedo looks washed out in Unity, make sure the Albedo texture has sRGB (Color Texture) ticked (default).
