PIXEL PACKERS - LIFT BOT  |  model + textures only, no code
===========================================================================
Size: ~1.5 m wide x 3.1 m long (forks included) x 2.2 m tall (mast), ~4,400 triangles.
Origin = ground level, centered. Robot faces +Z (forks point +Z). 1 unit = 1 meter.
Say if it's too big or small for your CTB boxes - just set the root Scale.

QUICK SETUP (about 2 minutes)
1. Drag the whole LiftBot folder into Assets/ (keep the files together).
2. Click LiftBot.obj in Project. In Inspector > Model tab: Scale Factor 1, Convert Units ON. Apply.
3. Make a Material (Create > Material), name it LiftBot_Mat, and assign:
     Standard shader:   Albedo = LiftBot_Albedo_Purple
                        Metallic = LiftBot_MetallicSmoothness (Smoothness Source: Metallic Alpha)
                        Emission ON (white, intensity ~1.5), Emission map = LiftBot_Emission
     URP / Lit shader:  Base Map = LiftBot_Albedo_Purple
                        Metallic Map = LiftBot_MetallicSmoothness (Source: Metallic Alpha)
                        Emission ON (white, HDR intensity ~1.5), Emission Map = LiftBot_Emission
4. Click LiftBot.obj > Materials tab > Use External Materials > pick LiftBot_Mat (or just drag
   the material onto the model in the scene).
5. Drag LiftBot.obj into the scene. Done - ONE material covers the whole robot.

If the team logo looks mirrored, set the root object's Scale X to -1 (shouldn't be needed).

PARTS (for animating later)
LiftBot.obj imports with these child objects:
  LiftBot_Body       - hull, head with visor eyes, pixel beacon, counterweight, logo panels
  LiftBot_Track_L/R  - tracks and wheels
  LiftBot_Mast       - two rails, top beam, tilt cylinders
  LiftBot_Carriage   - fork plate, 2 forks, backrest, side posts  -> move UP/DOWN (local Y) to lift
  LiftBot_Clamp      - signature hold-down gantry on the carriage -> move DOWN (local Y) onto the stack
All parts share the same origin, so they line up with no setup. Moving Carriage and Clamp in Y
is enough for lifting. If you ever need them separate, use the single OBJs in /Parts.
Carriage and Clamp should move together when lifting (make Clamp a child of Carriage,
then give Clamp its own extra downward offset to clamp).

WHAT MAKES IT NOT A PLAIN FORKLIFT
- Tracked chassis (not wheels) like the robots in the Earth Phase plan
- Robot head with glowing pixel eyes, and floating pixel-cube beacon from the logo's pixel trail
- Open-center twin-rail mast so the face stays visible
- Overhead HOLD-DOWN CLAMP that comes down on the stack so it can carry many boxes at once
- Brand hazard stripes are green/black instead of yellow/black

COLOR VARIANTS (for the other robots / other teams of robots)
LiftBot_Albedo_Blue / _Cyan / _Green.png - swap the Albedo texture only. Everything else stays.

TEXTURE NOTES
All textures are one 1024x1024 atlas (Albedo + Emission + MetallicSmoothness).
Brand colors used: #8d3adb  #1b51df  #2db9dc  #0ad600  #000000
Eyes, wheel caps, LED strips, tail lights, beacon cubes are on the Emission map - add Bloom to make them glow.
