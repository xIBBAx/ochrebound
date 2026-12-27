# ask_corner.py (after corner.py) : the white flowers beside and over the paper stall, one by one, and the things of the narrow window -> relief/masks/corner_<name>.png (front_corner.png's own pixels)
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/relief']
from masks import *
R='/mnt/d/ochrebound-handoff/menu360/'; im=cv2.imread(R+'relief/front_corner.png'); Y=44
T={'f1':(600,180,672,243,[(636,208)]),'f2':(660,178,716,225,[(683,202),(700,190)]),'f3':(665,245,741,294,[(700,266)]),'f4':(632,312,703,363,[(667,337)]),'f5':(620,353,651,380,[(636,366)]),'f6':(611,440,681,500,[(650,468),(625,470)]),'f7':(598,462,630,514,[(612,490)]),'f8':(598,260,640,320,[(612,290)]),
 'f9':(676,138,787,184,[(715,165),(690,160),(745,158),(772,152)]),'f10':(868,126,936,188,[(904,156)]),'f11':(936,106,1020,168,[(965,133),(988,142),(950,125),(1005,150)]),'f12':(968,160,1020,204,[(994,178)]),'f13':(924,169,989,225,[(955,197)]),'f14':(1080,156,1136,192,[(1095,170),(1124,176)]),'f15':(1044,168,1084,194,[(1066,180)]),'f16':(1084,198,1120,232,[(1100,215)]),'f17':(760,46,790,86,[(776,60)]),
 'lintel':(578,Y+730,726,Y+768,[(650,Y+750),(590,Y+750),(715,Y+750)]),'shl':(600,Y+769,651,Y+1000,[(625,Y+780),(645,Y+880),(608,Y+900)],[(675,Y+880)]),'shr':(651,Y+769,704,Y+1000,[(680,Y+780),(657,Y+880),(697,Y+900)],[(625,Y+880)]),'sill':(590,Y+998,716,Y+1024,[(650,Y+1012),(600,Y+1012),(705,Y+1012)])}
m=ask(im,T,pad=.3,least=320); v=im.copy().astype(np.float32); g=np.random.default_rng(5)
for n,k in m.items(): cv2.imwrite(R+f'relief/masks/corner_{n}.png',k.astype(np.uint8)*255); v[k]=v[k]*.45+g.uniform(0,255,3)*.55
cv2.imwrite('/tmp/w/sam3.jpg',cv2.resize(np.clip(v[:1120,560:1160],0,255).astype(np.uint8),None,fx=1.6,fy=1.6),[1,90])
