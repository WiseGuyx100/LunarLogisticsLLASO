# material definitions shared by preview / exporters. tint = linear-ish sRGB 0..1
def h(c): return tuple(int(c[i:i+2],16)/255 for i in (1,3,5))
MATS = {
 'PP_Armor':  dict(tex='PP_Armor',  tint=(1,1,1),            emis=None),
 'PP_Plate':  dict(tex='PP_Plate',  tint=(0.93,0.94,0.97),   emis=None),
 'PP_Purple': dict(tex='PP_Plate',  tint=h('#8d3adb'),       emis=None),
 'PP_Blue':   dict(tex='PP_Plate',  tint=h('#1b51df'),       emis=None),
 'PP_Metal':  dict(tex='PP_Metal',  tint=(1,1,1),            emis=None),
 'PP_Rail':   dict(tex='PP_Metal',  tint=(0.52,0.55,0.62),   emis=None),
 'PP_Rubber': dict(tex='PP_Rubber', tint=(1,1,1),            emis=None),
 'PP_Glow':   dict(tex='PP_Glow',   tint=(1,1,1),            emis=2.2),
 'PP_Lens':   dict(tex='PP_Lens',   tint=(1,1,1),            emis=2.0),
 'PP_Decal':  dict(tex='PP_Decal',  tint=(1,1,1),            emis=1.6),
}
