# pierfit.py : the painted pier (paint/pier.png) drawn onto the built one, corner to corner; a smooth pull of a few pixels that dies out around it -> up/pier.png (3072 x 2048), grey/pier_P.npy
import sys, subprocess; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
from scipy.interpolate import RBFInterpolator
import OpenEXR
V=View('pier'); W,H=1536,1024; x0,x1,z0,z1=-3.125,-1.475,-1.7,-.2; B=-.09
g=lambda x,y,z:(lambda u,v,d:(float(u)*W,float(v)*H))(*V.project(np.array([x,y,z],float)))
pairs=[((782,923),(x1+.2,-.8,z0-.2)),((662,863),(x0-.2,-.8,z0-.2)),((921.7,890),(x1+.2,-.8,B)),((783.3,850),(x1+.2,-.16,z0-.2)),((663,812),(x0-.2,-.16,z0-.2)),((921.5,813),(x1+.2,-.16,B)),
 ((786,830),(x1+.02,0,z0-.02)),((685,798),(x0-.02,0,z0-.02)),((905,800),(x1+.02,0,B)),((785.7,100),(x1,6.87,z0)),((691,135),(x0,6.87,z0)),((904,122),(x1,6.87,z1)),
 ((784,57),(x1+.12,7.33,z0-.12)),((785,85),(x1+.12,6.95,z0-.12)),((672,103),(x0-.12,7.33,z0-.12)),((672,129),(x0-.12,6.95,z0-.12)),((917.7,90.7),(x1+.12,7.33,B)),((917.7,114),(x1+.12,6.95,B))]
for y,(l,c,r) in((3.6,(687.5,786,904)),(5.4,(689,786,904.5)),(1.8,(686,786,904.5))):
    for px,p in((l,(x0,y,z0)),(c,(x1,y,z0)),(r,(x1,y,z1))): q=g(*p); pairs.append(((px,q[1]),p))
a=np.array([p for p,_ in pairs],float); b=np.array([g(*q) for _,q in pairs]); print('pull, pixels: median %.1f, most %.1f'%(np.median(np.linalg.norm(a-b,axis=1)),np.linalg.norm(a-b,axis=1).max()))
for i,j in((0,1),(0,2),(3,4),(3,5),(6,7),(6,8),(9,10),(9,11),(12,14),(12,16),(13,15),(13,17)):                  # a straight edge stays straight
    for t in(.25,.5,.75): a=np.vstack([a,a[i]*(1-t)+a[j]*t]); b=np.vstack([b,b[i]*(1-t)+b[j]*t])
ring=[(x,y) for x in range(480,1101,62) for y in range(-60,1100,62) if x<600 or x>985 or y>985 or y<0]
D=RBFInterpolator(np.r_[b,np.array(ring,float)],np.r_[a-b,np.zeros((len(ring),2))],kernel='thin_plate_spline',smoothing=.5)
gx,gy=np.meshgrid(np.arange(0,W+1,8),np.arange(0,H+1,8)); F=D(np.c_[gx.ravel(),gy.ravel()]).reshape(gx.shape+(2,)); far=np.clip(np.minimum(np.minimum(gx-480,1100-gx)/62.,1),0,1); F*=(far*far*(3-2*far))[...,None]
raw=R+'paint/pier.png'; big='/tmp/pier_up.png'; (not os.path.exists(big) or os.path.getmtime(big)<os.path.getmtime(raw)) and subprocess.run([sys.executable,R+'tools/upscale.py',raw,big,'3072','2048'],check=True); I=cv2.imread(big); h,w=I.shape[:2]; k=w/W
xx,yy=np.meshgrid((np.arange(w)+.5)/k,(np.arange(h)+.5)/k); f=lambda c:cv2.remap(F[...,c].astype(np.float32),(xx/8).astype(np.float32),(yy/8).astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
o=cv2.remap(I,((xx+f(0))*k-.5).astype(np.float32),((yy+f(1))*k-.5).astype(np.float32),cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REFLECT); cv2.imwrite(R+'up/pier.png',o)
for q in OpenEXR.File(R+'grey/pierview.exr').parts:
    for n,ch in q.channels.items():
        if 'Depth' in n: z=ch.pixels.astype(np.float32)
z=cv2.resize(z,(W,H),interpolation=cv2.INTER_NEAREST); P=V.points(np.where(z>1e4,0,z)); np.save(R+'grey/pier_P.npy',P.astype(np.float32))
s=1/np.maximum(np.where(z>1e4,1e4,z),1e-3); l=np.zeros_like(s); l[:,1:-1]=np.abs(s[:,2:]+s[:,:-2]-2*s[:,1:-1]); l[1:-1]=np.maximum(l[1:-1],np.abs(s[2:]+s[:-2]-2*s[1:-1])); q=cv2.resize(o,(W,H),interpolation=cv2.INTER_AREA); q[l>.004*s]=(255,0,255); cv2.imwrite('/tmp/o.jpg',np.hstack([cv2.resize(q[30:330,630:950],None,fx=2.5,fy=2.5,interpolation=cv2.INTER_NEAREST),cv2.resize(q[690:990,630:950],None,fx=2.5,fy=2.5,interpolation=cv2.INTER_NEAREST)]))
