# pierguide.py : what the west and the Sound painting show from their own eye towards the bridge's far pier, with the pier as it is built now laid over it in clay -> concepts/in/pier.png (to be painted), /tmp/pier_edges.jpg
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
import OpenEXR
def exr(p):
    for q in OpenEXR.File(p).parts:
        for n,ch in q.channels.items():
            if 'Combined' in n: c=ch.pixels
            if 'Depth' in n: z=ch.pixels
    return c.astype(np.float32),z.astype(np.float32)
V=View('pier'); w,h=1536,1024; r=V.rays(w,h)*100
def warp(name,img):
    u,v,z=View(name).project(V.e+r); m=np.clip(np.minimum(np.minimum(u,1-u),np.minimum(v,1-v))/.02,0,1)*(z>0); return sample(img,u,v,cv2.INTER_CUBIC),m[...,None]
a,ma=warp('sound',cv2.imread(R+'up/sound.png').astype(np.float32)); b,mb=warp('west',cv2.imread(R+'up/west.png').astype(np.float32)); o=np.where(mb>0,b*mb+a*(1-mb)*(ma>0),a*(ma>0)); print('covered %.1f%%'%(100*((ma>0)|(mb>0)).mean()))
nc,nz=exr('/tmp/pier_near.exr'); rs=lambda x,i=cv2.INTER_LINEAR:cv2.resize(x,(w,h),interpolation=i); nzr=rs(nz,cv2.INTER_NEAREST); P=V.points(np.where(nzr>1e4,0,nzr)); np.save('/tmp/pier_P.npy',P.astype(np.float32))
srgb=lambda x:np.where(x<=.0031308,x*12.92,1.055*np.clip(x,1e-6,None)**(1/2.4)-.055); clay=srgb(np.clip(rs(nc)[...,:3],0,1))[...,::-1]*255
e=np.zeros((h,w),np.uint8); s=1/np.maximum(np.where(nzr>1e4,1e4,nzr),1e-3); l=np.zeros_like(s); l[:,1:-1]=np.abs(s[:,2:]+s[:,:-2]-2*s[:,1:-1]); l[1:-1]=np.maximum(l[1:-1],np.abs(s[2:]+s[:-2]-2*s[1:-1])); e=l>.006*s
q=o.copy(); q[e]=(255,0,255); cv2.imwrite('/tmp/pier_edges.jpg',q); cv2.imwrite('/tmp/pier_clay.jpg',clay); cv2.imwrite('/tmp/pier_now.png',o)
# --- rough the whole pier in with its own painted stones: the side the house used to swallow, the foot, the plinth, and the dark where it meets the ground
X,Y,Z=[P[...,i] for i in range(3)]; x0,x1,z0,z1=-3.125,-1.475,-1.7,-.2; T=.16; on=(X>x0-T)&(X<x1+T)&(Z>z0-T)&(Z<z1+.12)&(Y<9.5)&(nzr<1e3)
front=on&(np.abs(Z-z0)<.03); side=on&((np.abs(X-x1)<.03)|((X>x1+.05)&(Z<z1+.1)&(Y<.02))); low=on&(Y<.04)&~front&~side; Q=P.copy(); yy=Y.copy()
b0=2.35                                                               # painted from here up: under it the stones are taken from higher on the pier
yy=np.where(yy<b0,b0+np.mod(yy-b0,3.0),yy)
Q[side]=np.stack([x0+.05+np.clip(1.0-(z1-Z[side])/(z1-z0),0,1)*(x1-x0-.1),yy[side],np.full(side.sum(),z0)],-1); f=front&(Y<b0); Q[f]=np.stack([X[f],yy[f],Z[f]],-1); Q[low]=np.stack([np.clip(X[low],x0+.05,x1-.05),np.clip(yy[low],b0,9),np.full(low.sum(),z0)],-1)
u,v,z=V.project(Q); s=sample(o,u,v,cv2.INTER_CUBIC); g=o.copy(); need=(side&(Y<7.3))|f|low; sh=np.where(side,.90,1.)*np.where(Y<-.1,.97,np.where(Y<.0,1.1,1.)); g[need]=(s*sh[...,None])[need]
ao=np.ones((h,w)); lane=(np.abs(Y+.8)<.03)&~on; d=np.hypot(np.maximum(np.maximum(x0-T-X,X-x1-T),0),np.maximum(np.maximum(z0-T-Z,Z-z1),0)); ao[lane]=1-.5*np.exp(-d[lane]/.35); g*=cv2.GaussianBlur(ao,(0,0),1.5)[...,None]*np.array([1.0,1,1]); 
m=cv2.GaussianBlur(need.astype(np.float32),(0,0),1.0)[...,None]; g=np.clip(g,0,255); cv2.imwrite(R+'shots/pier.png',g); q=g.copy(); q[e]=(255,0,255); cv2.imwrite('/tmp/pier_edges.jpg',q)
