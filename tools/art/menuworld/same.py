# same.py : which part of an older painting still shows what stands there now. The block-out it was painted over (grey/old) against the one of today, point by point -> cond/<view>_same.png
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
import OpenEXR
def exr(p):
    for q in OpenEXR.File(p).parts:
        for n,ch in q.channels.items():
            if 'Combined' in n: c=ch.pixels
            if 'Depth' in n: z=ch.pixels
    return c[...,3].astype(np.float32),np.minimum(z.astype(np.float32),1e4)
def top(d,v,l4):                                                          # what stands foremost
    na,nz=exr(f'{d}/{v}_near.exr'); ea,ez=exr(f'{d}/{v}_ext.exr'); return np.minimum(np.where(na>.5,nz,1e4),np.where(ea*(1-l4)>.5,ez,1e4))
for f in sorted(os.listdir(R+'grey/old')):
    if not f.endswith('_near.exr'): continue
    v=f[:-9]; l4=np.load(R+f'cond/{v}.npz')['l4'].astype(np.float32); a,b=1/top(R+'grey/old',v,l4),1/top(R+'grey',v,l4); m=(np.abs(a-b)>.015*np.maximum(a,b)+4e-4).astype(np.uint8); m=cv2.morphologyEx(m,cv2.MORPH_OPEN,np.ones((3,3),np.uint8)); m=cv2.dilate(m,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(17,17)))
    cv2.imwrite(R+f'cond/{v}_same.png',255*(1-m)); print(v,'changed %.2f%%'%(100*m.mean()))
