import sys, numpy as np
from robot import build, ROOF
import render
sc,J=build()
shift=np.array([0,-ROOF,0])
views={
 'hero':dict(eye=(15,3.5,20),target=(-0.5,4.8,2.5),fov=40),
 'side':dict(eye=(30,5.2,3),target=(0,5.2,3),fov=34),
 'front':dict(eye=(0,4.8,34),target=(0,5.2,0),fov=34),
 'carriage':dict(eye=(6.5,5.8,7.5),target=(0,7.6,0),fov=42),
 'arm':dict(eye=(7.5,2.5,10.5),target=(0,2.2,4.6),fov=44),
 'under':dict(eye=(7,-2,11),target=(0,8,0),fov=45),
}
want=sys.argv[1:] or list(views)
for k in want:
    v=views[k]; render.render(sc.parts, np.array([0,0,0.]), v['eye'], v['target'], v['fov'], W=1280, H=720, ss=2, out=f'/mnt/user-data/outputs/PixelPackers_RoofRailRobot/Previews/{k}.png')
